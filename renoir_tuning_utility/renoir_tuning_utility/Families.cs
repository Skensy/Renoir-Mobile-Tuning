using System;
using System.Management;
using System.Text.RegularExpressions;

namespace RyzenSMUBackend
{
    internal class Families
    {
        public static string[] FAM = { "RAVEN", "PICASSO", "DALI", "RENOIR/LUCIENNE", "MATISSE", "VANGOGH", "VERMEER", "CEZANNE/BARCELO", "REMBRANDT", "PHOENIX", "RAPHAEL/DRAGON RANGE" };
        public static int FAMID { get; protected set; }

        public static string CPUModel = "";

        //RAVEN - 0
        //PICASSO - 1
        //DALI - 2
        //RENOIR/LUCIENNE - 3
        //MATISSE - 4
        //VANGOGH - 5
        //VERMEER - 6
        //CEZANNE/BARCELO - 7
        //REMBRANDT - 8
        //PHOENIX - 9
        //RAPHAEL/DRAGON RANGE - 10

        public static void SetFam()
        {
            using (ManagementObjectSearcher myProcessorObject = new ManagementObjectSearcher("select Caption from Win32_Processor"))
            {
                foreach (ManagementObject obj in myProcessorObject.Get())
                {
                    if (obj["Caption"] != null)
                    {
                        CPUModel = obj["Caption"].ToString();
                    }
                }
            }

            FAMID = 99999;

            Match familyMatch = Regex.Match(CPUModel, @"\bFamily\s+(\d+)\b", RegexOptions.IgnoreCase);
            Match modelMatch = Regex.Match(CPUModel, @"\bModel\s+(\d+)\b", RegexOptions.IgnoreCase);

            if (familyMatch.Success && modelMatch.Success &&
                int.TryParse(familyMatch.Groups[1].Value, out int family) &&
                int.TryParse(modelMatch.Groups[1].Value, out int model))
            {
                if (family == 23) // Zen / Zen+ / Zen 2 (0x17)
                {
                    switch (model)
                    {
                        case 17:
                            FAMID = 0; // RAVEN
                            break;
                        case 24:
                            FAMID = 1; // PICASSO
                            break;
                        case 32:
                            FAMID = 2; // DALI
                            break;
                        case 96:
                        case 104:
                            FAMID = 3; // RENOIR/LUCIENNE
                            break;
                        case 113:
                            FAMID = 4; // MATISSE
                            break;
                        case 144:
                            FAMID = 5; // VANGOGH
                            break;
                    }
                }
                else if (family == 25) // Zen 3 / Zen 4 (0x19)
                {
                    switch (model)
                    {
                        case 33:
                            FAMID = 6; // VERMEER
                            break;
                        case 64:
                        case 68:
                            FAMID = 8; // REMBRANDT
                            break;
                        case 80:
                            FAMID = 7; // CEZANNE/BARCELO
                            break;
                    }
                }
            }

            Addresses.SetAddresses();
        }
    }
}
