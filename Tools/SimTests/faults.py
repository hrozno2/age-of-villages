# Throw-away: each deliberate fault below in a copy of the project, and whether the tests named beside it notice it.
# Usage, in the project's folder: faults.py <part> <parts>
import os, shutil, subprocess, sys

W, S = 'Assets/Game/Sim/War/', 'FullyQualifiedName~SmoothTickTests.'
FAULTS = [
    ('no-fault', W + 'FlowField.cs', '', '', S.rstrip('.') + '|FullyQualifiedName~StreamNeighboursTests|FullyQualifiedName~LaneRouteTests|FullyQualifiedName~MovementTests|FullyQualifiedName~HomeFieldTests'),
    ('looks-from-the-old-place', W + 'MovementSystem.cs', '                    west = a.Pos.X - SeparationRange;\n', '', 'FullyQualifiedName~GoldenChecksum|FullyQualifiedName~Movement|FullyQualifiedName~SmoothTickTests'),
    ('pushed-place-not-kept', W + 'MovementSystem.cs', '                    at[j] = b.Pos;\n', '', 'FullyQualifiedName~GoldenChecksum'),
    ('garbage-every-tick', W + 'MovementSystem.cs', 'var at = s.Places(); // of those', 'var at = (Vec2i[])s.Places().Clone(); // of those', S + 'MostTicks'),
]

part, parts = int(sys.argv[1]), int(sys.argv[2])
clean = {k: v for k, v in os.environ.items() if k in ('HOME', 'PATH', 'DOTNET_ROOT')}
clean['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
os.makedirs('out', exist_ok=True)
with open('out/faults-%d.txt' % part, 'w') as log:
    for name, file, old, new, tests in FAULTS[part::parts]:
        at = '/tmp/fault-' + name
        shutil.rmtree(at, ignore_errors=True)
        subprocess.run(['git', 'worktree', 'add', '-f', '-q', '--detach', at, 'HEAD'], check=True)
        text = open(os.path.join(at, file), encoding='utf-8-sig').read()
        assert old == '' or text.count(old) == 1, (name, text.count(old))
        if old: open(os.path.join(at, file), 'w', encoding='utf-8').write(text.replace(old, new))
        r = subprocess.run(['dotnet', 'test', 'Tools/SimTests', '-v', 'q', '--nologo', '--filter', tests], cwd=at, env=clean, capture_output=True, text=True)
        told = [l.strip() for l in (r.stdout + r.stderr).splitlines() if l.startswith(('Failed!', 'Passed!')) or ': error' in l or l.strip().startswith('Failed ')]
        verdict = 'NOTICED' if any(l.startswith('Failed!') for l in told) else 'DID NOT BUILD' if any(': error' in l for l in told) else 'not noticed'
        log.write(name + ': ' + verdict + '\n  ' + '\n  '.join(told[:14]) + '\n')
        log.flush()
