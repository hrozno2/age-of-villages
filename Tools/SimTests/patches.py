# Throw-away: puts named variants of the rules (patches.json) into a copy of the project. Usage: patches.py <patches.json> <project folder> <name>...
import json, os, sys
for name in sys.argv[3:]:
    for file, old, new in json.load(open(sys.argv[1]))[name]:
        p = os.path.join(sys.argv[2], file)
        s = open(p, encoding='utf-8-sig').read()
        assert s.count(old) == 1, (name, file, s.count(old), old[:80])
        open(p, 'w', encoding='utf-8').write(s.replace(old, new))
