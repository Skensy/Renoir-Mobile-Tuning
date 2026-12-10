using RyzenSmu;
using System;

namespace RyzenSMUBackend
{
    internal class SendCommand
    {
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

        private static Smu _ryzenAccess;
        private static readonly object _syncRoot = new object();

        public static int FAMID => Families.FAMID;

        private static Smu GetSmu()
        {
            lock (_syncRoot)
            {
                if (_ryzenAccess == null)
                {
                    _ryzenAccess = new Smu(false);
                }
                _ryzenAccess.Initialize();
                return _ryzenAccess;
            }
        }

        public static void Deinitialize()
        {
            lock (_syncRoot)
            {
                if (_ryzenAccess != null)
                {
                    _ryzenAccess.Dispose();
                    _ryzenAccess = null;
                }
            }
        }

        private static Smu.Status SendMp1Single(uint msg, uint value)
        {
            uint[] args = new uint[6];
            args[0] = value;
            return GetSmu().SendMp1(msg, ref args);
        }

        private static Smu.Status SendPsmuSingle(uint msg, uint value)
        {
            uint[] args = new uint[6];
            args[0] = value;
            return GetSmu().SendPsmu(msg, ref args);
        }

        private static Smu.Status SendMp1AndPsmu(uint mp1Msg, uint psmuMsg, uint value)
        {
            Smu smu = GetSmu();
            uint[] mp1Args = new uint[6];
            mp1Args[0] = value;
            Smu.Status mp1Status = smu.SendMp1(mp1Msg, ref mp1Args);

            uint[] psmuArgs = new uint[6];
            psmuArgs[0] = value;
            Smu.Status psmuStatus = smu.SendPsmu(psmuMsg, ref psmuArgs);

            return (mp1Status == Smu.Status.OK || psmuStatus == Smu.Status.OK) ? Smu.Status.OK : mp1Status;
        }

        //STAPM Limit (mW)
        public static Smu.Status set_stapm_limit(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x1a, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1AndPsmu(0x14, 0x31, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Fast Limit (mW)
        public static Smu.Status set_fast_limit(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x1b, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x15, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Slow Limit (mW)
        public static Smu.Status set_slow_limit(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x1c, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x16, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Slow time (seconds)
        public static Smu.Status set_slow_time(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x1d, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x17, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //STAPM Time (seconds)
        public static Smu.Status set_stapm_time(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x1e, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x18, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //TCTL Temp Limit (Celsius)
        public static Smu.Status set_tctl_temp(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x1f, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x19, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Skin Temp limit (Q8.8 fixed point: Celsius * 256)
        public static Smu.Status set_apu_skin_temp_limit(uint value)
        {
            switch (FAMID)
            {
                case 5:
                case 8:
                    return SendMp1Single(0x33, value);
                case 3:
                case 7:
                    return SendMp1Single(0x38, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM Current (mA)
        public static Smu.Status set_vrm_current(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x20, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x1a, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM SoC Current (mA)
        public static Smu.Status set_vrmsoc_current(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x21, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x1b, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM GFX Current (mA)
        public static Smu.Status set_vrmgfx_current(uint value)
        {
            switch (FAMID)
            {
                case 5:
                    return SendMp1Single(0x1c, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM CVIP Current (mA)
        public static Smu.Status set_vrmcvip_current(uint value)
        {
            switch (FAMID)
            {
                case 5:
                    return SendMp1Single(0x1d, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM Max Current (mA)
        public static Smu.Status set_vrmmax_current(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x22, value);
                case 5:
                    return SendMp1Single(0x1e, value);
                case 3:
                case 7:
                case 8:
                    return SendMp1Single(0x1c, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM GFX Max Current (mA)
        public static Smu.Status set_vrmgfxmax_current(uint value)
        {
            switch (FAMID)
            {
                case 5:
                    return SendMp1Single(0x1f, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VRM SoC Max Current (mA)
        public static Smu.Status set_vrmsocmax_current(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x23, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x1d, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //GFX Clock Max
        public static Smu.Status set_max_gfxclk_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x46, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //GFX Clock Min
        public static Smu.Status set_min_gfxclk_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x47, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //SoC Clock Max
        public static Smu.Status set_max_socclk_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x48, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //SoC Clock Min
        public static Smu.Status set_min_socclk_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x49, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //FCLK Clock Max
        public static Smu.Status set_max_fclk_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x4a, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //FCLK Clock Min
        public static Smu.Status set_min_fclk_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x4b, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VCN Clock Max
        public static Smu.Status set_max_vcn_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x4c, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //VCN Clock Min
        public static Smu.Status set_min_vcn_freq(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x4d, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //LCLK Clock Max
        public static Smu.Status set_max_lclk(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x4e, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //LCLK Clock Min
        public static Smu.Status set_min_lclk(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x4f, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Prochot Ramp
        public static Smu.Status set_prochot_deassertion_ramp(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x26, value);
                case 5:
                    return SendMp1Single(0x22, value);
                case 3:
                case 7:
                    return SendMp1Single(0x20, value);
                case 8:
                    return SendMp1Single(0x1f, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //GFX Clock (MHz)
        public static Smu.Status set_gfx_clk(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendPsmuSingle(0x89, value);
                case 8:
                    return SendPsmuSingle(0x1c, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Power Saving
        public static Smu.Status set_power_saving(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x19, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x12, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Max Performance
        public static Smu.Status set_max_performance(uint value)
        {
            switch (FAMID)
            {
                case 0:
                case 1:
                case 2:
                    return SendMp1Single(0x18, value);
                case 3:
                case 5:
                case 7:
                case 8:
                    return SendMp1Single(0x11, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set All Core OC
        public static Smu.Status set_oc_clk(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1AndPsmu(0x31, 0x19, value);
                case 4:
                case 6:
                    return SendMp1AndPsmu(0x26, 0x5c, value);
                case 8:
                    return SendPsmuSingle(0x19, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set Per Core OC
        public static Smu.Status set_per_core_oc_clk(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1AndPsmu(0x32, 0x1a, value);
                case 4:
                case 6:
                    return SendMp1AndPsmu(0x27, 0x5d, value);
                case 8:
                    return SendPsmuSingle(0x1a, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set OC Voltage
        public static Smu.Status set_oc_volt(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1AndPsmu(0x33, 0x1b, value);
                case 4:
                case 6:
                    return SendMp1AndPsmu(0x28, 0x61, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set All Core Curve Optimiser
        public static Smu.Status set_coall(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1Single(0x55, value);
                case 4:
                case 6:
                    return SendMp1Single(0x36, value);
                case 8:
                    return SendMp1Single(0x4c, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set Per Core Curve Optimiser
        public static Smu.Status set_coper(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1Single(0x54, value);
                case 4:
                case 6:
                    return SendMp1Single(0x35, value);
                case 8:
                    return SendMp1Single(0x4b, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set iGPU Curve Optimiser
        public static Smu.Status set_cogfx(uint value)
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1Single(0x64, value);
                case 8:
                    return SendPsmuSingle(0xb7, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Disable OC
        public static Smu.Status set_disable_oc()
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1AndPsmu(0x30, 0x1d, 0);
                case 4:
                case 6:
                    return SendMp1AndPsmu(0x25, 0x5b, 0);
                case 8:
                    return SendPsmuSingle(0x18, 0);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Enable OC
        public static Smu.Status set_enable_oc()
        {
            switch (FAMID)
            {
                case 3:
                case 7:
                    return SendMp1AndPsmu(0x2f, 0x1d, 0);
                case 4:
                case 6:
                    return SendMp1AndPsmu(0x24, 0x5a, 0);
                case 8:
                    return SendPsmuSingle(0x17, 0);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set PPT
        public static Smu.Status set_ppt(uint value)
        {
            switch (FAMID)
            {
                case 4:
                case 6:
                    return SendPsmuSingle(0x53, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set TDC
        public static Smu.Status set_tdc(uint value)
        {
            switch (FAMID)
            {
                case 4:
                case 6:
                    return SendPsmuSingle(0x54, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }

        //Set EDC
        public static Smu.Status set_edc(uint value)
        {
            switch (FAMID)
            {
                case 4:
                case 6:
                    return SendPsmuSingle(0x55, value);
                default:
                    return Smu.Status.UNKNOWN_CMD;
            }
        }
    }
}
