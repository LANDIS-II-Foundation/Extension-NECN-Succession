//  Cohort LAI log: for a chosen set of sites, each July, every cohort's wood and leaf biomass, its
//  own LAI (the curve that sets its growth limit), its contribution to site LAI under stand-level
//  LAI, and the site's tree LAI and wood. Written to NECN-cohort-lai-log.csv when the main input
//  file names a site list with the optional keyword CohortLAILogSites.
//
//  The site list is a text file of "Row Column" pairs (1-based, as LANDIS-II numbers them), one
//  site per line; blank lines, lines starting with # or with a header word are skipped.

using Landis.Core;
using Landis.Utilities;
using Landis.SpatialModeling;
using Landis.Library.UniversalCohorts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Landis.Extension.Succession.NECN
{
    public static class CohortLAILog
    {
        public const string FileName = "NECN-cohort-lai-log.csv";
        public const int LogMonth = 6;   // July, the month NECN reports site LAI for

        private static HashSet<long> sites;
        private static StreamWriter log;
        private static int ncols;

        public static bool Enabled { get { return log != null; } }

        public static void Initialize(string siteFile)
        {
            if (string.IsNullOrWhiteSpace(siteFile)) return;
            ncols = PlugIn.ModelCore.Landscape.Columns;
            sites = new HashSet<long>();
            int lineNo = 0;
            foreach (string raw in File.ReadAllLines(siteFile))
            {
                lineNo++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(new char[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
                int row, col;
                if (f.Length < 2 || !int.TryParse(f[0], out row) || !int.TryParse(f[1], out col))
                {
                    if (lineNo == 1) continue;   // a header line
                    throw new InputValueException(line, "Line {0} of {1} is not a row and a column", lineNo, siteFile);
                }
                sites.Add(Key(row, col));
            }
            log = new StreamWriter(FileName, false);
            log.WriteLine("Time,Month,Row,Column,ClimateRegion,SpeciesName,CohortAge,CohortWoodBiomass,CohortLeafBiomass,CohortLAI,SiteLAIContribution,SiteTreeLAI,SiteWoodBiomass");
            PlugIn.ModelCore.UI.WriteLine("   Cohort LAI log: {0} site(s) from {1}, written to {2} each July.", sites.Count, siteFile, FileName);
        }

        private static long Key(int row, int col) { return (long) row * (ncols + 1) + col; }

        public static bool IsLogged(ActiveSite site)
        {
            return log != null && Main.Month == LogMonth && sites.Contains(Key(site.Location.Row, site.Location.Column));
        }

        // own_lai: the cohort's own LAI (its growth limit); site_lai: its contribution to site LAI
        public static void Write(ICohort cohort, ActiveSite site, double own_lai, double site_lai)
        {
            dynamic p = cohort.Data.AdditionalParameters;
            CultureInfo c = CultureInfo.InvariantCulture;
            log.WriteLine(string.Join(",", new string[] {
                PlugIn.ModelCore.CurrentTime.ToString(c), (Main.Month + 1).ToString(c),
                site.Location.Row.ToString(c), site.Location.Column.ToString(c),
                PlugIn.ModelCore.Ecoregion[site].Name, cohort.Species.Name, cohort.Data.Age.ToString(c),
                ((double) p.WoodBiomass).ToString("0.###", c), ((double) p.LeafBiomass).ToString("0.###", c),
                own_lai.ToString("0.#####", c), site_lai.ToString("0.#####", c),
                SiteVars.SiteTreeLAI[site].ToString("0.#####", c), SiteVars.TotalWoodBiomass[site].ToString("0.###", c) }));
        }

        public static void Flush() { if (log != null) log.Flush(); }
    }
}
