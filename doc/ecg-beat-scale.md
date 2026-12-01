# ECG beat scale

## What changed

The overlay trace in `src/overlay.html` no longer maps BPM through a 0..1 level that scales one P-QRS-T template on both axes. Time on the chart stays a fixed window. Beat spacing follows the RR period. QRS width stays fixed in milliseconds. Peak height follows `bpm/60` until the stroke would leave the chart.

## Why 75 and 112 looked almost the same size

`beatStyle` was:

```text
level = clamp((bpm - 48) / 84, 0, 1)
period = 60 / bpm
amplitude = 0.42 + 0.58 * level
width = min(0.53 - 0.23 * level, period * 0.88)
```

`period` was already `60/bpm`, so the number of peaks in the window already tracked the rate. The drawn size did not. `level` squeezed both axes into a short range, and `sampleTrace` multiplied the whole template by `width`, so P, QRS, T, and the flats inside the template grew and shrank together.

| BPM | level | amplitude | template width | QRS (0.34 to 0.62 of that width) | R travel, fraction of chart height |
| --- | --- | --- | --- | --- | --- |
| 75 | 0.321 | 0.606 | 0.456 s | 128 ms | 0.26 |
| 112 | 0.762 | 0.862 | 0.355 s | 99 ms | 0.37 |

Chart travel is `amplitude * 0.94 * 0.46`. There was no random height per beat. The compressed map is what kept the complexes close.

## Formula

Sweep is constant. The buffer is still 817 samples at `1/96` s. The segment from the first drawn sample to the last is `816/96 = 8.5` s.

Period of one beat:

```text
period = 60 / bpm
```

QRS is 90 ms. In the template the QRS is the isoelectric span from `0.34` to `0.62` (fraction `0.28`). The complex keeps that shape at a fixed duration:

```text
width = 0.09 / (0.62 - 0.34)
```

about 321 ms. P and T stay on the same template, so they stay proportional to the QRS and do not follow BPM. What changes with BPM is the baseline after the complex:

```text
gap = period - width
```

`pulse` returns 0 past the end of the template, which is that baseline. A beat that starts again before the template ends (above about 187 BPM) cuts the tail of T. The QRS itself still fits until the period drops below about 199 ms.

Vertical amplitude is one value per beat, taken when that beat starts. Reference is 60 BPM. The clamp is the amplitude whose R peak (`0.94`) stays `traceTopMargin` below the top of the canvas. Draw geometry is `traceMiddle = 0.65` and `traceScale = 0.46`.

```text
maxAmplitude = (0.65 - 0.12) / (0.94 * 0.46)
baseAmplitude = maxAmplitude * 60 / 120
amplitude = min(maxAmplitude, baseAmplitude * bpm / 60)
```

`120` is the BPM where the peak reaches the margin. At or below 120 BPM the R peak rises `(bpm / 120) * 0.53` of the chart height above the midline. Above 120 BPM it stays there, so the stroke does not run into the BPM readout or the status label. 75 and 112 are both below the clamp, so their heights stay in the ratio `112/75`.

The buffer stays at 96 Hz. The R tip is narrower than one sample, so a plain point sample misses the apex by a different amount on each beat. `holdShape` writes a local crest (P, Q, R, S, T) in full on the sample whose interval contains that vertex. Every beat at the same BPM reaches the same height.

## Removed

- `level = clamp((bpm - 48) / 84, 0, 1)`
- amplitude range `0.42 + 0.58 * level`
- template width `min(0.53 - 0.23 * level, period * 0.88)`

## Peaks in the current window

`T = 8.5` s. Count of periods in that span is `T * bpm / 60`. Ratio equals `112/75`.

| BPM | Period | Periods in 8.5 s | QRS |
| --- | --- | --- | --- |
| 75 | 0.800 s | 10.625 | 8.64 samples (90 ms at 96 Hz) |
| 112 | 0.5357 s | 15.867 | 8.64 samples |
| 112/75 | | 1.493 | 1 |

A single frame shows 10 or 11 R peaks at 75 BPM and 15 or 16 at 112 BPM, depending on phase. The rate of peaks is the ratio above.

## Left alone

Palette and trace color, `.status i`, BPM type, transparent background, demo and live modes, `{{...}}` tokens filled by `InterfaceText.ApplyOverlay`, and the `/state` fields `bpm`, `min`, `avg`, `max`, `seconds`, `demo`, `status`. Samples already stored in the buffer are still not rewritten when BPM changes.
