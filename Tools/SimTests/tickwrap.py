# Throw-away: puts a clock round chosen functions of the rules in a copy of the project, for TickCost.
# Usage: tickwrap.py <project folder> Class.Method,Class.Method,...
import os, re, sys
root, names = sys.argv[1], [n for n in sys.argv[2].split(',') if n]
files = {}
for folder, _, list_ in os.walk(os.path.join(root, 'Assets/Game/Sim')):
    for f in list_:
        if f.endswith('.cs'):
            p = os.path.join(folder, f)
            files[p] = open(p, encoding='utf-8-sig').read()

def split(params):
    out, depth, at = [], 0, ''
    for ch in params:
        if ch in '<([': depth += 1
        if ch in '>)]': depth -= 1
        if ch == ',' and depth == 0: out.append(at); at = ''
        else: at += ch
    if at.strip(): out.append(at)
    return out

def arg(p):
    p = p.split('=')[0].strip()
    parts = p.split()
    way = parts[0] + ' ' if parts[0] in ('ref', 'out', 'in') else ''
    return way + parts[-1]

done = []
for k, name in enumerate(names):
    cls, method = name.rsplit('.', 1)
    found = 0
    for p, text in files.items():
        if not re.search(r'\b(class|struct) ' + re.escape(cls) + r'\b', text): continue
        at = 0
        while True:
            m = re.compile(r'^([ \t]*)((?:(?:public|internal|private|static|override|virtual|sealed) )*)((?:[\w.]+(?:<[^\n()]*?>)?(?:\[\])?) )' + re.escape(method) + r'\(', re.M).search(text, at)
            if not m: break
            i, depth = m.end(), 1
            while depth: depth += {'(': 1, ')': -1}.get(text[i], 0); i += 1
            params = text[m.end():i - 1]
            head = m.group(1) + m.group(2) + m.group(3)
            if m.group(3).strip() in ('return', 'new', 'else') or text[i:i + 40].lstrip()[:1] not in ('{', '='): at = m.end(); continue
            call = method + '__(' + ', '.join(arg(x) for x in split(params)) + ')'
            ret = '' if m.group(3).strip() == 'void' else 'return '
            wrap = head + method + '(' + params + ') { long t__ = AgeOfVillages.Sim.Tests.TickClock.In(); try { ' + ret + call + '; } finally { AgeOfVillages.Sim.Tests.TickClock.Out(' + str(k) + ', t__); } }\n'
            inner = re.sub(r'\b(override|virtual) ', '', head) + method + '__(' + params + ')'
            text = text[:m.start()] + wrap + inner + text[i:]
            at = m.start() + len(wrap) + len(inner)
            found += 1
        files[p] = text
    print(name, found, 'wrapped')
    done.append(name)
for p, text in files.items(): open(p, 'w', encoding='utf-8').write(text)
open(os.path.join(root, 'Tools/SimTests/Shim/TickClockNames.cs'), 'w').write('namespace AgeOfVillages.Sim.Tests { public static partial class TickClock { static TickClock() { Names = new[] { ' + ', '.join('"' + n + '"' for n in done) + ' }; } } }\n')
