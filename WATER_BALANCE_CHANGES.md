# Two changes to NECN's monthly water balance

Branch `cohort-lai-output` (jameslamping/Extension-NECN-Succession), on
mslucash/Extension-NECN-Succession master `1ef1aab`.

## Summary

NECN's soil emptied too early in the summer: it transpired at the potential
rate until the soil was nearly empty, then ran dry in a single month, and base
flow kept draining water below the wilting point. Two changes to
`SoilWater.Run` fix this:

1. **Actual evapotranspiration follows Thornthwaite-Mather drawdown.** Once
   the month's rain and snowmelt are used up, transpiration slows as the soil
   dries, instead of running at the full PET until the soil is empty.
2. **Base flow drains only water above the wilting point.** Before, it took a
   share of all soil water, including water plants cannot use.

No input parameters are added or renamed, and existing scenarios run
unchanged. The same two rules are used in the drought-mortality spin-up
(`DroughtMortality.SpinUpWater`), which has its own copy of the water balance,
so the spun-up CWD and soil-water history agree with the run that follows.

## 1. Actual evapotranspiration

### Before

```csharp
if (soilWater - waterEmpty >= remainingPET)
    tempAET = remainingPET;
else
    tempAET = Math.Min(remainingPET * ((soilWater - waterEmpty) / (waterFull - waterEmpty)), soilWater - waterEmpty);
```

AET was the full remaining PET whenever the plant-available water was at least
that large, whatever share of the soil's capacity that was. This is a monthly
form of the HBV rule (Bergström 1992), but with the threshold set by the
month's PET, not by a share of capacity. Two things follow:

- In a dry summer, a soil with 12 cm of available water and 11 cm of PET loses
  11 cm in one month at no water stress. The next month it has about 1 cm left
  and AET collapses. Water stress appears suddenly instead of building up.
- Water stress (AET / PET) stays at 1 until the soil is almost empty, so
  monthly climatic water deficit and plant-available water both jump between
  "none" and "severe".

### After

```csharp
// SoilWater.ActualEvapotranspiration
double availableCapacity = waterFull - waterEmpty;
double availableNow = Math.Max(soilWater - waterEmpty, 0.0);       // after this month's input
double monthInput   = Math.Max(soilWater - startSoilWater, 0.0);   // rain + snowmelt - surface evaporation - storm flow
if (monthInput >= remainingPET)
    aet = remainingPET;
else
{
    double stored = Math.Max(availableNow - monthInput, 0.0);      // available water carried over from last month
    aet = monthInput + stored * (1.0 - Math.Exp(-(remainingPET - monthInput) / availableCapacity));
}
aet = Math.Max(Math.Min(aet, availableNow), 0.0);
```

This is the Thornthwaite-Mather (1955) accounting used by many monthly water
balances, among them TerraClimate (Abatzoglou et al. 2018):

- The month's water input meets PET first. When input is at least PET, AET
  equals PET. Wet months are unchanged from before.
- The rest of the demand draws on the water stored at the start of the month,
  at a rate proportional to how full the soil is: dS/dPET = -S / capacity, so
  S_end = S_start × exp(-unmet PET / capacity).
- A full soil meeting 11 cm of unmet PET with 16 cm of capacity gives up about
  8 cm, not 11 cm. A half-full soil gives up about 4.0 cm.

`startSoilWater` is the soil water carried over from the previous month, read
at the top of `Run` before rain and snowmelt are added.

## 2. Base flow

### Before

```csharp
baseFlow = soilWater * baseFlowFraction; // this can draw down soil water below PWP
```

### After

```csharp
// SoilWater.BaseFlow
baseFlow = Math.Max(soilWater - waterEmpty, 0.0) * baseFlowFraction;
```

Base flow took a fixed share of **all** soil water every month, including the
water held below the wilting point. With a typical `BaseFlowFraction` of
0.1-0.15 and about 10 cm held below the wilting point, a soil at the wilting
point still lost 1-1.5 cm a month. That left a deficit below the wilting point
that autumn rain had to refill before plants could use any of it. The
drought-mortality spin-up already carried a commented-out line pointing this
way ("Water above permanent wilting point can be drained by baseflow;
otherwise, baseflow does not occur").

Water above field capacity at the end of the month is still added to base
flow as before (`surplus`). Storm flow is unchanged.

**Meaning of `BaseFlowFraction`:** it is now the share of plant-available
water (above the wilting point) that drains each month, not the share of all
soil water. The same value drains less water than before. In the test below,
about half the previous value matched the reference best.

## Evidence

Mount Rainier landscape (MORA), 8 largest climate regions, typical soil of
each, single-cell runs 1991-2020 with daily gridMET weather. The comparison is
with TerraClimate's monthly water balance at 200 points per region. "Wetness"
is end-of-month soil water as a share of what the soil can hold for plants.

| Run | Jul / Aug / Sep wetness | Wetness RMSE | Summer AET vs TerraClimate | Months a year at the wilting point |
|---|---|---|---|---|
| Original NECN | 0.17 / 0.02 / 0.09 | 0.24 | 0.91 | 1.6 |
| Original, base flow switched off | 0.32 / 0.12 / 0.23 | 0.14 | 1.02 | 0.1 |
| Base flow above the wilting point only | 0.36 / 0.14 / 0.19 | 0.16 | 1.07 | 0.02 |
| Both changes, base flow × 0.5 | 0.54 / 0.33 / 0.35 | 0.06 | 1.00 | 0 |
| TerraClimate | 0.58 / 0.41 / 0.47 | | | |

Monthly AET averaged over the regions, cm:

| Month | Original | Both changes | TerraClimate |
|---|---|---|---|
| Jun | 8.7 | 8.5 | 9.0 |
| Jul | 10.9 | 9.4 | 8.4 |
| Aug | 4.0 | 6.4 | 6.6 |
| Sep | 4.0 | 5.8 | 6.2 |

Base flow alone does not explain the problem. With base flow switched off, the
original rule still transpires 11.5 cm in July against TerraClimate's 8.4, and
the soil still empties in August. The AET rule is what changes the shape of
the summer drawdown.

Caveats:

- **The reference is not independent.** TerraClimate is a model, and it uses
  Thornthwaite-Mather drawdown itself, so part of the closer match is by
  construction. The case for the change rests mainly on the physics: water
  uptake slows as the soil dries, and water below the wilting point does not
  drain as base flow. Comparisons with measured soil moisture (SMAP, SCAN/USCRN,
  flux towers) would be the stronger test.
- **One landscape, one climate.** MORA has wet winters and dry summers, where
  the summer drawdown matters most. Landscapes with summer rain will change
  less, because more months have input at or above PET.
- **PET is unchanged.** NECN's PET there is about 0.75 of TerraClimate's
  (Penman-Monteith reference ET), which these changes do not address.

## What else changes in a run

Everything downstream of monthly soil water and AET:

- **Growth water limit.** Plant-available water (the mean of the month's
  highest and lowest available water) stays higher through late summer, so
  late-summer water limits on growth are milder and July's are slightly
  stronger. Species water-limit parameters calibrated under the old rule
  should be checked.
- **Climatic water deficit (CWD).** Summer CWD is spread more evenly across
  July to September instead of piling up in August and September. This
  affects establishment (CWD limits) and drought mortality.
- **Decomposition, anaerobic effect and dry days.** These follow soil water
  and the available-water / PET ratio.
- **Leaching.** Less base flow in dry months means less mineral N leaving in
  stream flow.

## Possible ways to propose it upstream

- **As the new default**, which this branch does. It needs no new parameters.
  Base-flow maps calibrated under the old rule drain less than before and may
  need a larger `BaseFlowFraction`.
- **Behind a keyword**, if the maintainers prefer the old behaviour by
  default. For example `WaterBalanceMethod  ThornthwaiteMather` (or
  `Original`) in the NECN input file, read by `InputParameterParser`. The two
  helpers make this a one-line switch in each of the two places.
- **Relation to the Foundation's `evapotranspiration` branch.** That branch
  (Katie McQuillan's transpiration revision, still marked TODO) rewrites the
  same part of `SoilWater.Run`. The drawdown rule is about how fast stored
  water can be withdrawn within a month, so it should carry over to whichever
  transpiration scheme is adopted. The base-flow change is independent of it.

## Files

- `src/SoilWater.cs`: new `ActualEvapotranspiration` and `BaseFlow` helpers;
  `Run` uses both and records `startSoilWater`.
- `src/DroughtMortality.cs`: `SpinUpWater` uses the same two helpers.

## References

- Abatzoglou, J.T., Dobrowski, S.Z., Parks, S.A., Hegewisch, K.C. (2018).
  TerraClimate, a high-resolution global dataset of monthly climate and
  climatic water balance from 1958-2015. *Scientific Data* 5, 170191.
- Bergström, S. (1992). *The HBV model: its structure and applications.*
  SMHI Reports Hydrology 4.
- Thornthwaite, C.W., Mather, J.R. (1955). The water balance. *Publications
  in Climatology* 8(1).
