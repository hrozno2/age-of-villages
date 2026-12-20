#!/usr/bin/env bash
# The final battle's batch (Assets/Game/Sim.Tests/FinalBattleBatch.cs), without Unity: whole battles of bots on the
# Black Spire, over seeds and over who marches with the player. See the class for SIEGE_SEEDS, SIEGE_KINDS, SIEGE_SET.
set -euo pipefail
cd "$(dirname "$0")/.."
bash Tools/sim-test.sh --filter "FullyQualifiedName~FinalBattleBatch.SiegeBatch" --logger "console;verbosity=normal" | sed -n '/## Siege batch/,/## End/p;/error/p;/Failed/,$p'
