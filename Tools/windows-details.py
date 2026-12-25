#!/usr/bin/env python3
"""Writes the game's name, maker and version into what Windows shows of a built program: Properties > Details, Task
Manager, the taskbar's menu. Unity leaves only its own version and copyright there and has no setting for it.
Usage: Tools/windows-details.py <program.exe> <name and maker> <X.Y.Z>     (Tools/build-release.sh does it)

The new details are longer than Unity's, so they go into a section of their own at the end of the file, and the program's
list of resources is pointed at them. Nothing else in it changes. A signature, should there ever be one, comes after this.
"""
import struct
import sys

SECTION = b".details"


def text(s):
    return (s + "\0").encode("utf-16-le")


def padded(b, to=4):
    return b + bytes(-len(b) % to)


def block(key, value=b"", inside=(), is_text=False):
    """One piece of a version resource: its length, its value's length, its kind, its name, its value, the pieces inside."""
    b = padded(bytes(6) + text(key)) + value
    for one in inside:
        b = padded(b) + one
    return struct.pack("<HHH", len(b), len(value) // 2 if is_text else len(value), is_text) + b[6:]


def details(name, version, copyright):
    a, b, c = map(int, version.split("."))
    number = (a << 16 | b, c << 16) * 2
    fixed = struct.pack("<13I", 0xFEEF04BD, 0x10000, *number, 0x3F, 0, 0x40004, 1, 0, 0, 0)
    lines = {"CompanyName": name, "FileDescription": name, "FileVersion": version, "LegalCopyright": copyright, "ProductName": name, "ProductVersion": version}
    english = block("040904b0", inside=[block(k, text(v), is_text=True) for k, v in lines.items()])
    return block("VS_VERSION_INFO", fixed, [block("StringFileInfo", inside=[english]), block("VarFileInfo", inside=[block("Translation", struct.pack("<HH", 0x409, 1200))])])


def main(path, name, version):
    b = bytearray(open(path, "rb").read())
    number = lambda at: struct.unpack_from("<I", b, at)[0]
    pe = number(0x3C)
    if struct.unpack_from("<H", b, pe + 4)[0] != 0x8664:
        sys.exit(path + ": not for the processors of ordinary PCs (x64)")
    count, optional = struct.unpack_from("<H", b, pe + 6)[0], struct.unpack_from("<H", b, pe + 20)[0]
    table = pe + 24 + optional
    sections = [struct.unpack_from("<8s4I", b, table + 40 * i) for i in range(count)]  # name, size, address, size and place in the file
    _, _, resources_at, _, resources = next(s for s in sections if s[0].startswith(b".rsrc"))
    new_header = table + 40 * count
    if any(s[0] == SECTION for s in sections) or any(b[new_header:new_header + 40]) or number(pe + 24 + 112 + 32):
        sys.exit(path + ": not a program as Unity builds it (changed already, signed, or no room)")
    # The list of resources: kind 16 (version), then its only name, then its only language.
    entry = 0
    for wanted in (16, None, None):
        entries = struct.unpack_from("<HH", b, resources + entry + 12)
        pairs = [struct.unpack_from("<II", b, resources + entry + 16 + 8 * i) for i in range(sum(entries))]
        entry = next(to for key, to in pairs if wanted in (None, key)) & 0x7FFFFFFF
    entry += resources
    place = number(entry) - resources_at + resources
    old = bytes(b[place:place + number(entry + 4)])
    unitys = old[old.index(text("LegalCopyright")) + len(text("LegalCopyright")):].decode("utf-16-le").lstrip("\0").split("\0")[0]

    new, in_memory, in_file = details(name, version, unitys), number(pe + 24 + 32), number(pe + 24 + 36)
    address = max(-(-(s[2] + max(s[1], s[3])) // in_memory) * in_memory for s in sections)
    b = bytearray(padded(b, in_file))
    struct.pack_into("<8s4I12xI", b, new_header, SECTION, len(new), address, len(padded(new, in_file)), len(b), 0x40000040)
    struct.pack_into("<H", b, pe + 6, count + 1)
    struct.pack_into("<I", b, pe + 24 + 56, address + len(padded(new, in_memory)))
    struct.pack_into("<II", b, entry, address, len(new))
    open(path, "wb").write(b + padded(new, in_file))
    print("%s: %s %s, %s" % (path, name, version, unitys))


main(*sys.argv[1:])
