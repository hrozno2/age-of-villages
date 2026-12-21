# Performance target: what the Mac must hit

Survey month: **November 2026** (Steam Hardware & Software Survey).
Goal from the owner: 60 fps on Medium settings on 2/3 of Steam machines. Worst case 55%. 60 fps is the floor.
We can only measure on one machine: an Apple Mac with an M1 Max.
Assumed: 32-core GPU, 64 GB RAM. (Not checked against the real machine. If it is the 24-core, the Mac is slower and every budget below shrinks by about 20%.)

## Result in one table

| Line | GPU of the machine on that line | GPU score | Mac GPU budget | CPU on that line | Mac main-thread budget |
|---|---|---|---|---|---|
| 66.7% (2/3) | GeForce GTX 1660 Ti (67.1% of machines are at or above it) | 12,534 | **13.9 ms** | typical 6-core, e.g. Ryzen 5 3600 to i5-11400 | **11.8 ms** |
| 55% (worst case) | GeForce RTX 2060 SUPER / Radeon RX 6600 XT (55.0% / 55.2%) | 16,448 | **18.3 ms**, but cap at 16.7 | bottom of the 8-core band, e.g. i7-10700 / Ryzen 7 3700X | **13.5 ms** |

Use the 66.7% numbers as the working budget. They are the tighter ones.
Leave about 15% headroom for spikes: **aim for about 12 ms GPU and about 10 ms main thread on the Mac, on Medium.**
The 55% line is only a fallback. It is not looser in practice, because the CPU line (13.5 ms) is tighter than its GPU line.

## Method (short)

1. Took every GPU line in the November 2026 survey (96 named GPUs, 91.55% of machines) plus "Other" (8.49%).
2. Gave each GPU its **PassMark G3D Mark** from one list (videocardbenchmark.net). Same benchmark for all.
3. Sorted by score. Added the shares from the fastest down. Read off where the total crosses 66.7% and 55%.
4. Found the Mac's score on the same scale (see below). Ratio = target score / Mac score. Budget = 16.7 ms x ratio.

### Choices I made (please check)

- **"Other" 8.49%** gets 6,000 (a GTX 1050 Ti to Radeon 780M class, i.e. slow-to-low-mid). The result is not sensitive to this. Anything from 1,500 to 14,000 moves the 2/3 line by at most one card. Only a score above 15,000 for all of "Other" moves it (to the RTX 3070 Laptop, 14,992).
- **Generic integrated names** (the survey does not say which chip): "AMD Radeon Graphics" (all three spellings, 3.18% total) = 3,000. "Intel(R) Graphics" = 2,500. "Intel UHD Graphics" = 1,543 (PassMark's generic row). These sit far below both lines, so the guess does not matter.
- **Three scores were not on the PassMark list I could read**, so they are estimates: GTX 1070 Ti = 14,300; RTX 5060 Ti = 22,000 (8 GB 21,636 / 16 GB 22,641); RX 9060 XT = 19,900. Intel HD 520 / HD 620 used the closest PassMark rows (858 / 916). RX 570 uses the shared "RX 470/570" row (7,902). RTX 3050 desktop uses the 8 GB score (12,444).
- Mac share on Steam is 2.25%, Apple M2 alone 2.05%. Apple GPUs are not itemised in the GPU list (they sit inside "Other").

## Mac score on the same scale (the weakest step)

PassMark G3D Mark has **no Apple GPU entries** (it is a DirectX test). So the Mac needs a bridge.
Bridge used: **3DMark Wild Life Extreme**, which runs the same scene in Metal on Mac and DirectX/Vulkan on PC.
Notebookcheck: M1 Max 32-core = 20,261. RTX 3070 Laptop = 19,749 (-3%). RTX 4070 Laptop = 21,363 (+5%). RTX 3070 Ti Laptop = 21,359 (+5%).
Other tests agree roughly: GFXBench Aztec High about 8% below an RTX 4070 Laptop; GFXBench Car Chase about 7% below an RTX 4050 Laptop.

**Used: M1 Max = 15,000 G3D-equivalent** (about an RTX 3070 Laptop; PassMark: 3070 Laptop 14,992, 4070 Laptop 19,456, 4050 Laptop 14,189).
I chose the upper-middle of the plausible range on purpose. A faster assumed Mac gives a tighter budget, which is the safe direction.

Sensitivity (Mac GPU budget for the 66.7% line / the 55% line):

| Assumed M1 Max score | 66.7% line | 55% line |
|---|---|---|
| 13,000 (RTX 3060 Laptop class) | 16.1 ms | 21.1 ms (cap 16.7) |
| **15,000 (used)** | **13.9 ms** | **18.3 ms** |
| 19,000 (RTX 4070 Laptop class) | 11.0 ms | 14.5 ms |

## GPUs around the two lines (PassMark G3D Mark, Nov 2026 shares)

"Cumulative" = share of all machines at or above this GPU (shares divided by 100.04 so the list plus Other sums to 100%).

| GPU | Share | G3D score | Cumulative |
|---|---|---|---|
| GeForce RTX 3060 | 3.74% | 16,871 | 51.3% |
| GeForce RTX 5060 Laptop | 2.70% | 16,787 | 54.0% |
| GeForce RTX 5050 | 0.27% | 16,639 | 54.2% |
| **GeForce RTX 2060 SUPER** | 0.73% | 16,448 | **55.0%  <- 55% line** |
| Radeon RX 6600 XT | 0.28% | 16,448 | 55.2% |
| Radeon RX 7600 | 0.54% | 16,429 | 55.8% |
| GeForce RTX 2070 | 0.43% | 16,056 | 56.2% |
| Radeon RX 5700 XT | 0.55% | 16,009 | 56.8% |
| GeForce GTX 1080 | 0.39% | 15,610 | 57.1% |
| Radeon RX 6600 | 0.84% | 15,026 | 58.0% |
| GeForce RTX 3070 Laptop | 0.42% | 14,992 | 58.4% (about the Mac) |
| GeForce GTX 1070 Ti (est.) | 0.20% | 14,300 | 58.6% |
| GeForce RTX 4050 Laptop | 1.81% | 14,189 | 60.4% |
| GeForce RTX 2060 | 1.58% | 14,068 | 62.0% |
| GeForce RTX 5050 Laptop | 0.52% | 13,932 | 62.5% |
| GeForce GTX 1070 | 0.61% | 13,510 | 63.1% |
| GeForce RTX 3060 Laptop | 1.75% | 13,089 | 64.9% |
| GeForce GTX 1660 SUPER | 1.36% | 12,653 | 66.2% |
| **GeForce GTX 1660 Ti** | 0.86% | 12,534 | **67.1%  <- 2/3 line** |
| GeForce RTX 3050 (desktop) | 3.26% | 12,444 | 70.4% |
| GeForce RTX 3050 Laptop | 0.34% | 11,718 | 70.7% |
| GeForce GTX 1660 | 0.45% | 11,613 | 71.1% |

Note the cliff just below the 2/3 line: RTX 3050 (3.26%) and GTX 1650 (7,859; 2.41%) are popular. Meeting the 2/3 line does **not** cover them. They sit in the bottom third.
Mac-class machines are in the top 58% of Steam. So the Mac is a **faster-than-the-line** machine, which is why the budget is under 16.7 ms.

## CPU line (main thread)

Steam physical cores (Nov 2026): 4 or fewer 14.95% (2 cores 2.71%, 4 cores 12.14%), 6 cores 27.13%, 8 or more 57.73%.
So the 66.7% point falls inside the 6-core band (57.7% have 8+, 84.9% have 6+). About the top third of 6-core CPUs is above the line.
Single-thread speed, PassMark CPU Mark single-thread rating (cpubenchmark.net):

| CPU | Single-thread |
|---|---|
| Apple M1 Max (10 core) | 3,827 |
| Ryzen 5 7600 | 3,907 |
| Core i5-12400 | 3,466 |
| Ryzen 5 5600 | 3,254 |
| Ryzen 5 5500 | 3,063 |
| Core i5-11400 | 2,979 |
| Ryzen 5 3600 | 2,557 |
| Core i5-10400 | 2,556 |
| Core i5-9400F | 2,420 |

- **66.7% line:** a 6-core around 2,700 (between Ryzen 5 3600 / i5-10400 and i5-11400). Ratio 2,700 / 3,827 = 0.71. Budget 16.7 x 0.71 = **11.8 ms**.
- **55% line:** low end of the 8-core band, about 3,100. Ratio 0.81. Budget **13.5 ms**.
- Range for the 6-core band is 2,400 to 3,900, so the 2/3 budget could be 10.5 to 16 ms depending on which 6-core you pick. 2,700 is a judgement, not a measurement.
- The 15% of machines with 4 cores or fewer are below both lines. Do not count on them. Make sure the game does not need more than 4 threads to hold the main thread budget.

## Main uncertainty

1. **Mac to PC bridge.** The M1 Max score is borrowed from 3DMark Wild Life Extreme. Other tests put it between an RTX 4050 Laptop and an RTX 4070 Laptop. That is about +-25% on the GPU budget (see sensitivity table).
2. **Metal versus DirectX.** PassMark is DirectX. Unity on Metal has its own driver costs. Unity on Windows (DX11/DX12) has more CPU overhead per draw call than Metal, so the Mac may flatter the CPU side of PC. Treat the main-thread budget as the less certain of the two.
3. **Laptop versus desktop.** The survey mixes laptop and desktop chips of the same name. PassMark scores for laptop parts are the real laptop numbers, but power limits vary by model.
4. **Resolution.** PassMark runs at a fixed resolution. Steam: 1080p 49.9%, 1440p 22.3%, 2560x1600 5.4%, 4K 5.1%, ultrawide 3440x1440 3.3%. About half of players are above 1080p. These budgets assume the Mac test renders at **1920x1080**. Test at 1080p, and also check 1440p separately (about 1.8x the pixels).
5. **Survey bias.** Steam survey is sampled from Steam users, not from buyers of this game. Other details: RAM 16 GB 41.4%, 32 GB 37.4%, 8 GB 7.3% (so keep Medium inside about 8 GB for the weakest 7%). Survey GPU names for the integrated chips are generic.
6. **Same-name chips differ.** E.g. RTX 3050 comes as 6 GB and 8 GB; "AMD Radeon Graphics" is many chips. Used the common variant.

## Sources

- Steam Hardware & Software Survey, November 2026: https://store.steampowered.com/hwsurvey/ (CPU cores, RAM, resolution, Mac share) and https://store.steampowered.com/hwsurvey/videocard/ (GPU shares)
- PassMark G3D Mark full list: https://www.videocardbenchmark.net/gpu_list.php
- PassMark single-thread CPU chart: https://www.cpubenchmark.net/singleThread.html
- M1 Max 32-core, 3DMark Wild Life Extreme and GFXBench comparisons: https://www.notebookcheck.net/Apple-M1-Max-32-Core-GPU-Benchmarks-and-Specs.579797.0.html
- Numbers were read through an automatic page reader, which can summarise lossy. Spot-check the table rows next to the two lines against the sources before relying on them to the last decimal.
