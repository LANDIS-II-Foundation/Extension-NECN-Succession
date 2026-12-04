# Cohort LAI log

This branch starts from [mslucash/Extension-NECN-Succession](https://github.com/mslucash/Extension-NECN-Succession) (NECN 8.3.2 with stand-level site LAI, Climate Library v6 and T. Estabrook's speed updates) and adds:

1. **A fix.** The stand-level LAI change had lost the line that makes a species with `MaximumLAI` 0 take foliage-only LAI (it ended up inside a comment), so such species added no site LAI. It is restored.
2. **An optional cohort LAI log**, to see how individual cohorts fare under stand-level competition on a landscape, not only in single-cell runs.

## The log

Add one line to the NECN main input file, after the optional map outputs (`Write_PET_Map`) and before `WaterDecayFunction`:

```
CohortLAILogSites   extensions/lai_sites.txt
```

The file lists the sites to log, one `Row Column` pair per line (1-based, as LANDIS-II numbers them); a header line, blank lines and lines starting with `#` are skipped. Each July (the month NECN reports site LAI for), for every cohort on those sites, `NECN-cohort-lai-log.csv` gets one row:

| Column | Meaning |
|---|---|
| `Time`, `Month` | Year of the run, month (7) |
| `Row`, `Column`, `ClimateRegion` | The site |
| `SpeciesName`, `CohortAge` | The cohort |
| `CohortWoodBiomass`, `CohortLeafBiomass` | g/m2, before the month's growth |
| `CohortLAI` | The cohort's own LAI, `MaximumLAI * woodC / (KLAI + woodC)`: what sets its growth limit |
| `SiteLAIContribution` | Its share of site LAI under stand-level LAI, `MaximumLAI * woodC / (KLAI + siteWoodC)` |
| `SiteTreeLAI` | The site's tree LAI at the start of the month (the sum of the contributions) |
| `SiteWoodBiomass` | The site's wood, g/m2 |

Without the keyword nothing is written and nothing changes. With it the simulation is unchanged: on a 144-site block of the Mount Rainier landscape, 3 years with a fixed seed, `NECN-succession-log.csv` and `NECN-succession-monthly-log.csv` are byte-identical with and without the log, and each site's contributions sum to its `SiteTreeLAI` and its cohorts' wood to its `SiteWoodBiomass`.

Log a sample of sites, not the whole landscape: a site with 15 cohorts writes 15 rows a year. [NECN Forge](https://github.com/jameslamping/necnforge) writes the site list from the cells under the FIA plots TreeMap places on the landscape.

A scenario with this keyword needs this build: other NECN versions stop at it ("Found the name CohortLAILogSites but expected WaterDecayFunction").

## Build

As for NECN: the LANDIS-II library DLLs go in `src/lib/` (Climate Library v6, InitialCommunity.Universal v2, Metadata v2, Parameters v2, Succession v10, UniversalCohorts v2), then

```bash
cd src
dotnet build -c Release
```

The DLL (`src/bin/Release/netstandard2.0/Landis.Extension.Succession.NECN-v8.dll`) replaces the installed one, or is mounted over the copy in a Docker image.
