using System;
using RyzenSmu;
using RyzenSMUBackend;

namespace PowerSettings
{
    public class PmTableVersion
    {
        public UInt32 TableVersion { get; set; }
        public UInt32 TctlTempOffset { get; set; }
        public UInt32 StapmLimitOffset { get; set; }
        public UInt32 SlowLimitOffset { get; set; }
        public UInt32 StapmTimeOffset { get; set; }
        public UInt32 CurrentLimitOffset { get; set; }
        public UInt32 SlowTimeOffset { get; set; }
        public UInt32 FastLimitOffset { get; set; }
        public UInt32 MaxCurrentLimitOffset { get; set; }
        public UInt32 SstLimitOffset { get; set; }
        public UInt32 GfxClkOffset { get; set; }
    }

    public class PowerSetting
    {
        public String Name { get; set; }
        public UInt32 SettingsVersion { get; protected set; }

        public UInt32 TctlTemp { get; set; }
        public UInt32 StapmLimit { get; set; }
        public UInt32 SlowTime { get; set; }
        public UInt32 StapmTime { get; set; }
        public UInt32 CurrentLimit { get; set; }
        public UInt32 SlowLimit { get; set; }
        public UInt32 FastLimit { get; set; }
        public UInt32 MaxCurrentLimit { get; set; }
        public UInt32 SstLimit { get; set; }
        public UInt32 GfxClk { get; set; }
        public bool SmartReapply { get; set; }

        public bool ApplyStapmLimit { get; set; } = true;
        public bool ApplyFastLimit { get; set; } = true;
        public bool ApplySlowLimit { get; set; } = true;
        public bool ApplySlowTime { get; set; } = true;
        public bool ApplyStapmTime { get; set; } = true;
        public bool ApplyTctlTemp { get; set; } = true;
        public bool ApplyCurrentLimit { get; set; } = true;
        public bool ApplyMaxCurrentLimit { get; set; } = true;
        public bool ApplySstLimit { get; set; } = true;
        public bool ApplyGfxClk { get; set; } = false;

        public PmTableVersion TableInfo;

        public PowerSetting() : this(0)
        {
        }

        public PowerSetting(UInt32 TableVersion)
        {
            Name = "";
            SettingsVersion = 1;

            FastLimit = 0;
            SlowLimit = 0;
            StapmLimit = 0;
            SlowTime = 0;
            StapmTime = 0;

            TctlTemp = 0;
            CurrentLimit = 0;
            MaxCurrentLimit = 0;
            SstLimit = 0;
            GfxClk = 0;

            TableInfo = new PmTableVersion();
            TableInfo.TableVersion = TableVersion;
            if (!Init())
            {
                Name = "invalid";
            }
        }

        private bool Init()
        {
            TableInfo.StapmLimitOffset = 0x0;
            TableInfo.FastLimitOffset = 0x2;
            TableInfo.SlowLimitOffset = 0x4;
            TableInfo.CurrentLimitOffset = 0x8;
            TableInfo.MaxCurrentLimitOffset = 0xC;
            TableInfo.TctlTempOffset = 0x10;
            TableInfo.SstLimitOffset = 0x16;

            switch (TableInfo.TableVersion)
            {
                case (UInt32)0x00370003:
                case (UInt32)0x00370004:
                    TableInfo.StapmTimeOffset = 0x220;
                    TableInfo.SlowTimeOffset = 0x221;
                    break;
                case (UInt32)0x00370005:
                    TableInfo.StapmTimeOffset = 0x227;
                    TableInfo.SlowTimeOffset = 0x228;
                    break;
                default:
                    return false;
            }
            return true;
        }

        public bool CheckAndReapply(UInt32 Address)
        {
            if (Address == 0 || TableInfo == null)
            {
                return false;
            }

            int reappliedCount = 0;

            // Power limits in PMTable are in Watts; settings store milliwatts (* 1000)
            if (ApplyStapmLimit && StapmLimit > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.StapmLimitOffset) * 1000f - StapmLimit) >= 50f)
            {
                SendCommand.set_stapm_limit(StapmLimit);
                reappliedCount++;
            }

            if (ApplyFastLimit && FastLimit > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.FastLimitOffset) * 1000f - FastLimit) >= 50f)
            {
                SendCommand.set_fast_limit(FastLimit);
                reappliedCount++;
            }

            if (ApplySlowLimit && SlowLimit > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.SlowLimitOffset) * 1000f - SlowLimit) >= 50f)
            {
                SendCommand.set_slow_limit(SlowLimit);
                reappliedCount++;
            }

            // Time limits in PMTable and settings are both in seconds
            if (ApplySlowTime && SlowTime > 0 && TableInfo.SlowTimeOffset > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.SlowTimeOffset) - SlowTime) >= 0.5f)
            {
                SendCommand.set_slow_time(SlowTime);
                reappliedCount++;
            }

            if (ApplyStapmTime && StapmTime > 0 && TableInfo.StapmTimeOffset > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.StapmTimeOffset) - StapmTime) >= 0.5f)
            {
                SendCommand.set_stapm_time(StapmTime);
                reappliedCount++;
            }

            // TctlTemp in PMTable and settings are both in Celsius
            if (ApplyTctlTemp && TctlTemp > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.TctlTempOffset) - TctlTemp) >= 0.5f)
            {
                SendCommand.set_tctl_temp(TctlTemp);
                reappliedCount++;
            }

            // Current limits in PMTable are in Amps; settings store milliamps (* 1000)
            if (ApplyCurrentLimit && CurrentLimit > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.CurrentLimitOffset) * 1000f - CurrentLimit) >= 500f)
            {
                SendCommand.set_vrm_current(CurrentLimit);
                reappliedCount++;
            }

            if (ApplyMaxCurrentLimit && MaxCurrentLimit > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.MaxCurrentLimitOffset) * 1000f - MaxCurrentLimit) >= 500f)
            {
                SendCommand.set_vrmmax_current(MaxCurrentLimit);
                reappliedCount++;
            }

            // Skin temp limit in PMTable is in Celsius; settings store Celsius * 256 (Q8.8)
            if (ApplySstLimit && SstLimit > 0 && TableInfo.SstLimitOffset > 0 &&
                Math.Abs(Smu.ReadFloat(Address, TableInfo.SstLimitOffset) * 256f - SstLimit) >= 128f)
            {
                SendCommand.set_apu_skin_temp_limit(SstLimit);
                reappliedCount++;
            }

            if (reappliedCount > 0 && ApplyGfxClk && GfxClk > 0)
            {
                SendCommand.set_gfx_clk(GfxClk);
            }

            return true;
        }

        public bool ApplySettings()
        {
            bool allOk = true;

            if (ApplyStapmLimit && StapmLimit != 0)
            {
                if (SendCommand.set_stapm_limit(StapmLimit) != Smu.Status.OK) allOk = false;
            }

            if (ApplyFastLimit && FastLimit != 0)
            {
                if (SendCommand.set_fast_limit(FastLimit) != Smu.Status.OK) allOk = false;
            }

            if (ApplySlowLimit && SlowLimit != 0)
            {
                if (SendCommand.set_slow_limit(SlowLimit) != Smu.Status.OK) allOk = false;
            }

            if (ApplySlowTime && SlowTime != 0)
            {
                if (SendCommand.set_slow_time(SlowTime) != Smu.Status.OK) allOk = false;
            }

            if (ApplyStapmTime && StapmTime != 0)
            {
                if (SendCommand.set_stapm_time(StapmTime) != Smu.Status.OK) allOk = false;
            }

            if (ApplyTctlTemp && TctlTemp != 0)
            {
                if (SendCommand.set_tctl_temp(TctlTemp) != Smu.Status.OK) allOk = false;
            }

            if (ApplyCurrentLimit && CurrentLimit != 0)
            {
                if (SendCommand.set_vrm_current(CurrentLimit) != Smu.Status.OK) allOk = false;
            }

            if (ApplyMaxCurrentLimit && MaxCurrentLimit != 0)
            {
                if (SendCommand.set_vrmmax_current(MaxCurrentLimit) != Smu.Status.OK) allOk = false;
            }

            if (ApplySstLimit && SstLimit != 0)
            {
                if (SendCommand.set_apu_skin_temp_limit(SstLimit) != Smu.Status.OK) allOk = false;
            }

            if (ApplyGfxClk && GfxClk != 0)
            {
                if (SendCommand.set_gfx_clk(GfxClk) != Smu.Status.OK) allOk = false;
            }

            return allOk;
        }
    }
}
