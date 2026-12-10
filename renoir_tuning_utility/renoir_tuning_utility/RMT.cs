using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using PowerSettings;
using RyzenSmu;
using RyzenSMUBackend;

namespace renoir_tuning_utility
{
    public partial class RMT : Form
    {
        [DllImport("inpoutx64.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPhysLong(UIntPtr memAddress, out uint Data);

        [DllImport("inpoutx64.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsInpOutDriverOpen();

        private static float ReadFloat(uint Address, uint Offset)
        {
            uint Data = 0;
            try
            {
                GetPhysLong((UIntPtr)(Address + Offset), out Data);
            }
            catch (Exception)
            {
                return 0f;
            }

            byte[] bytes = BitConverter.GetBytes(Data);
            return BitConverter.ToSingle(bytes, 0);
        }

        private static UInt32 ReadUInt32(uint Address, uint Offset)
        {
            uint Data = 0;
            try
            {
                GetPhysLong((UIntPtr)(Address + Offset), out Data);
            }
            catch (Exception)
            {
                return 0;
            }

            byte[] bytes = BitConverter.GetBytes(Data);
            return BitConverter.ToUInt32(bytes, 0);
        }

        private static void SetNumericValueSafe(NumericUpDown control, float rawValue, decimal fallback)
        {
            if (float.IsNaN(rawValue) || float.IsInfinity(rawValue))
            {
                control.Value = ClampDecimal(fallback, control.Minimum, control.Maximum);
                return;
            }

            decimal val = Math.Round((decimal)rawValue, control.DecimalPlaces);
            control.Value = ClampDecimal(val, control.Minimum, control.Maximum);
        }

        private static void SetNumericValueSafe(NumericUpDown control, decimal value)
        {
            control.Value = ClampDecimal(Math.Round(value, control.DecimalPlaces), control.Minimum, control.Maximum);
        }

        private static decimal ClampDecimal(decimal value, decimal min, decimal max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        uint[] Args;
        uint Address;
        bool EnableDebug;
        bool LoadValues;
        bool DumpTable;
        bool InpOutAvailable;
        bool IsLoadingValues;
        UInt32 PMTableVersion;
        SystemMonitor MonitorForm;

        PerformanceCounter cpuCounter;
        int CbResult;

        List<float> PowerDraw;

        public RMT()
        {
            EnableDebug = false;
            LoadValues = true;
            DumpTable = true;

            InitializeComponent();
            this.FormClosing += RMT_FormClosing;

            checkFastLimit.Checked = true;
            checkSlowLimit.Checked = true;
            checkStapmLimit.Checked = true;
            checkSlowTime.Checked = true;
            checkStapmTime.Checked = true;
            checkTctlTemp.Checked = true;
            checkCurrentLimit.Checked = true;
            checkMaxCurrentLimit.Checked = true;
            checkSttLimit.Checked = true;

            checkBoxGfx.Checked = false;
            upDownGfx.Enabled = false;

            Families.SetFam();

            string cpuName = "Unknown CPU";
            Smu startupSmu = null;
            try
            {
                startupSmu = new Smu(EnableDebug);
                startupSmu.Initialize();
                cpuName = startupSmu.GetCpuName();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Failed to initialize WinRing0 driver:\n" + ex.Message +
                    "\n\nPlease make sure WinRing0x64.dll and WinRing0x64.sys are in the application directory and run as Administrator.",
                    "Driver Initialization Error");
            }

            labelRenoirMobileTuning.Text = "RMT v1.3.0 Beta | " + cpuName;

            try
            {
                int time = 0;
                while (!IsInpOutDriverOpen() && time < 100)
                {
                    time++;
                    Thread.Sleep(1);
                }

                InpOutAvailable = IsInpOutDriverOpen();
                if (!InpOutAvailable)
                {
                    MessageBox.Show("Failed to load InpOutx64 driver.\nPlease run InstallDriver.exe and check that the application is running with administrator privileges.");
                }
            }
            catch (DllNotFoundException)
            {
                InpOutAvailable = false;
                MessageBox.Show("inpoutx64.dll was not found.\nPlease ensure inpoutx64.dll is present in the application directory.", "Missing Dependency");
            }
            catch (Exception ex)
            {
                InpOutAvailable = false;
                MessageBox.Show("Failed to load InpOutx64 driver:\n" + ex.Message, "Driver Error");
            }

            try
            {
                if (LoadValues && startupSmu != null && InpOutAvailable)
                {
                    Args = new uint[6];
                    if (startupSmu.SendPsmu(0x6, ref Args) == Smu.Status.OK)
                    {
                        PMTableVersion = Args[0];
                    }

                    Args = new uint[6];
                    if (startupSmu.SendPsmu(0x66, ref Args) == Smu.Status.OK)
                    {
                        //Set Address and reset Args[]
                        Address = Args[0];
                        Args = new uint[6];

                        //Dump the Power Monitoring Table
                        startupSmu.SendPsmu(0x65, ref Args);
                        //Sleep so that the SMU has time to dump the PM Table properly.
                        Thread.Sleep(100);

                        if (DumpTable && Address != 0)
                        {
                            for (int i = 0; i <= 1000 && ReadFloat(Address, 0x0) == 0f; i++)
                            {
                                if (i == 999)
                                    MessageBox.Show("Unable to read PM Table via InpOutx64. Check the application permissions and see if anything is stopping InpOutx64 from working.");
                                Thread.Sleep(1);
                            }

                            UInt32[] SmuVersionArgs = new UInt32[6];
                            string[] TableDump = new string[705];
                            Args = new uint[6];
                            startupSmu.SendMp1(0x2, ref Args);
                            for (int i = 0; i < 6; i++)
                            {
                                SmuVersionArgs[i] = Args[i];
                            }
                            Thread.Sleep(1);

                            TableDump[0] = labelRenoirMobileTuning.Text;
                            string hexVersion = $"{SmuVersionArgs[0]:X8}";
                            string SmuVersion = hexVersion.Substring(2, 2) + "." + hexVersion.Substring(4, 2) + "." + hexVersion.Substring(6, 2);
                            TableDump[1] = $"SMU Version: {SmuVersionArgs[0]:X8}";
                            TableDump[2] = "SMU Version: " + SmuVersion;
                            TableDump[3] = $"PMTableBaseAddress: 0x{Address:X8}";
                            float CurrentValue = 0.0F;
                            bool OnlyZero = true;
                            for (UInt32 i = 0; i <= 700; i++)
                            {
                                CurrentValue = Smu.ReadFloat(Address, i);
                                if (OnlyZero && CurrentValue != 0.0F)
                                {
                                    OnlyZero = false;
                                }
                                TableDump[4 + i] = $"0x{i:X4}\t{CurrentValue:F4}";
                            }
                            File.WriteAllLines("PMTableDump.log", TableDump);
                            if (OnlyZero)
                            {
                                MessageBox.Show("Error Dumping the PM Table\nThe PM Table only contains zeros!", "Power Monitoring Table Dump:");
                            }
                        }

                        //Loading of table info with static offsets
                        IsLoadingValues = true;
                        try
                        {
                            //Stapm Limit
                            try
                            {
                                SetNumericValueSafe(upDownStapmLimit, Smu.ReadFloat(Address, 0x0), 15);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "StapmLimit Load Error");
                                upDownStapmLimit.Value = 15;
                            }

                            //Fast Limit
                            try
                            {
                                SetNumericValueSafe(upDownFastLimit, Smu.ReadFloat(Address, 0x2), 21);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "FastLimit Load Error");
                                upDownFastLimit.Value = 21;
                            }

                            //Slow Limit
                            try
                            {
                                SetNumericValueSafe(upDownSlowLimit, Smu.ReadFloat(Address, 0x4), 18);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "SlowLimit Load Error");
                                upDownSlowLimit.Value = 18;
                            }

                            //Current Limit
                            try
                            {
                                SetNumericValueSafe(upDownCurrentLimit, Smu.ReadFloat(Address, 0x8), 25);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "CurrentLimit Load Error");
                                upDownCurrentLimit.Value = 25;
                            }

                            //TctlTemp
                            try
                            {
                                SetNumericValueSafe(upDownTctlTemp, Smu.ReadFloat(Address, 0x10), 80);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "TctlTemp Load Error");
                                upDownTctlTemp.Value = 80;
                            }

                            //Max Current Limit
                            try
                            {
                                SetNumericValueSafe(upDownMaxCurrentLimit, Smu.ReadFloat(Address, 0xC), 50);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "MaxCurrentLimit Load Error");
                                upDownMaxCurrentLimit.Value = 50;
                            }

                            //Skin Temperature Limit
                            try
                            {
                                SetNumericValueSafe(upDownSttLimit, Smu.ReadFloat(Address, 0x16), 0);
                            }
                            catch (Exception e)
                            {
                                MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "SttLimit Load Error");
                                upDownSttLimit.Value = 0;
                            }

                            if (upDownSttLimit.Value == 0)
                            {
                                checkSttLimit.Checked = false;
                                upDownSttLimit.Enabled = false;
                            }

                            switch (PMTableVersion)
                            {
                                case 0x00370005:
                                    //A15 at time of testing
                                    PMTableVersion = 0x00370005;

                                    //Stapm Time
                                    try
                                    {
                                        SetNumericValueSafe(upDownStapmTime, Smu.ReadFloat(Address, 0x227), 300);
                                    }
                                    catch (Exception e)
                                    {
                                        MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "StapmTime Load Error");
                                        upDownStapmTime.Value = 300;
                                    }

                                    //Slow Time
                                    try
                                    {
                                        SetNumericValueSafe(upDownSlowTime, Smu.ReadFloat(Address, 0x228), 3);
                                    }
                                    catch (Exception e)
                                    {
                                        MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "SlowTime Load Error");
                                        upDownSlowTime.Value = 3;
                                    }
                                    break;

                                case 0x00370003:
                                case 0x00370004:
                                    //G14 At time of testing
                                    PMTableVersion = 0x00370004;

                                    //Stapm Time
                                    try
                                    {
                                        SetNumericValueSafe(upDownStapmTime, Smu.ReadFloat(Address, 0x220), 300);
                                    }
                                    catch (Exception e)
                                    {
                                        MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "StapmTime Load Error");
                                        upDownStapmTime.Value = 300;
                                    }

                                    //Slow Time
                                    try
                                    {
                                        SetNumericValueSafe(upDownSlowTime, Smu.ReadFloat(Address, 0x221), 3);
                                    }
                                    catch (Exception e)
                                    {
                                        MessageBox.Show("Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version\n" + e.ToString(), "SlowTime Load Error");
                                        upDownSlowTime.Value = 3;
                                    }
                                    break;

                                default:
                                    MessageBox.Show($"Please send your PMTableDump.log to the devs!\nMost Likely a new/unsupported Power Monitoring Table version (0x{PMTableVersion:X8})", "Table Version Error");
                                    break;
                            }
                        }
                        finally
                        {
                            IsLoadingValues = false;
                        }

                        //Update Current Settings if user just wants those settings re-applied
                        UpdateCurrentSettings();
                    }
                }
            }
            finally
            {
                startupSmu?.Dispose();
            }
        }

        private void RMT_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (MonitorForm != null && !MonitorForm.IsDisposed)
            {
                MonitorForm.Close();
                MonitorForm = null;
            }
            SendCommand.Deinitialize();
        }

        public bool CheckSettings(float FastLimit, float SlowLimit, float StapmLimit, float SlowTime, float StapmTime, float TctlTemp, float CurrentLimit, float MaxCurrentLimit, object sender, EventArgs e)
        {
            bool fl = FastLimit != (float)upDownFastLimit.Value && checkFastLimit.Checked;
            bool sl = SlowLimit != (float)upDownSlowLimit.Value && checkSlowLimit.Checked;
            bool stl = StapmLimit != (float)upDownStapmLimit.Value && checkStapmLimit.Checked;
            bool st = SlowTime != (float)upDownSlowTime.Value && checkSlowTime.Checked;
            bool stt = StapmTime != (float)upDownStapmTime.Value && checkStapmTime.Checked;
            bool tctl = TctlTemp != (float)upDownTctlTemp.Value && checkTctlTemp.Checked;
            bool cl = CurrentLimit != (float)upDownCurrentLimit.Value && checkCurrentLimit.Checked;
            bool mcl = MaxCurrentLimit != (float)upDownMaxCurrentLimit.Value && checkMaxCurrentLimit.Checked;

            if (fl || sl || stl || st || stt || tctl || cl || mcl)
            {
                ApplySettings_Click_1(sender, e);
                return true;
            }

            return false;
        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }

        private void Form1_Resize(object sender, EventArgs e)
        {

        }

        private void checkTctlTemp_CheckedChanged(object sender, EventArgs e)
        {
            upDownTctlTemp.Enabled = checkTctlTemp.Checked;
        }

        private void checkStapmLimit_CheckedChanged(object sender, EventArgs e)
        {
            upDownStapmLimit.Enabled = checkStapmLimit.Checked;
        }

        private void checkSlowTime_CheckedChanged(object sender, EventArgs e)
        {
            upDownSlowTime.Enabled = checkSlowTime.Checked;
        }

        private void checkStapmTime_CheckedChanged(object sender, EventArgs e)
        {
            upDownStapmTime.Enabled = checkStapmTime.Checked;
        }

        private void checkCurrentLimit_CheckedChanged(object sender, EventArgs e)
        {
            upDownCurrentLimit.Enabled = checkCurrentLimit.Checked;
        }

        private void ApplySettings_Click_1(object sender, EventArgs e)
        {
            labelLog.Text = "Log:\n";
            labelLog.Update();

            int i = 0;
            Smu.Status[] Statuses = new Smu.Status[10];

            try
            {
                if (checkStapmLimit.Checked)
                {
                    Statuses[i++] = SendCommand.set_stapm_limit(Convert.ToUInt32(upDownStapmLimit.Value * 1000));
                    labelLog.Text += $"STAPM Power Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkFastLimit.Checked)
                {
                    Statuses[i++] = SendCommand.set_fast_limit(Convert.ToUInt32(upDownFastLimit.Value * 1000));
                    labelLog.Text += $"Fast Power Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkSlowLimit.Checked)
                {
                    Statuses[i++] = SendCommand.set_slow_limit(Convert.ToUInt32(upDownSlowLimit.Value * 1000));
                    labelLog.Text += $"Slow Power Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkSlowTime.Checked)
                {
                    Statuses[i++] = SendCommand.set_slow_time(Convert.ToUInt32(upDownSlowTime.Value));
                    labelLog.Text += $"Fast Boost Duration: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkStapmTime.Checked)
                {
                    Statuses[i++] = SendCommand.set_stapm_time(Convert.ToUInt32(upDownStapmTime.Value));
                    labelLog.Text += $"Slow Boost Duration: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkTctlTemp.Checked)
                {
                    Statuses[i++] = SendCommand.set_tctl_temp(Convert.ToUInt32(upDownTctlTemp.Value));
                    labelLog.Text += $"Temperature Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkCurrentLimit.Checked)
                {
                    Statuses[i++] = SendCommand.set_vrm_current(Convert.ToUInt32(upDownCurrentLimit.Value * 1000));
                    labelLog.Text += $"Current Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkMaxCurrentLimit.Checked)
                {
                    Statuses[i++] = SendCommand.set_vrmmax_current(Convert.ToUInt32(upDownMaxCurrentLimit.Value * 1000));
                    labelLog.Text += $"Maximum Current Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkSttLimit.Checked)
                {
                    Statuses[i++] = SendCommand.set_apu_skin_temp_limit(Convert.ToUInt32(upDownSttLimit.Value * 256));
                    labelLog.Text += $"Skin Temperature Limit: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }

                if (checkBoxGfx.Checked)
                {
                    Statuses[i++] = SendCommand.set_gfx_clk(Convert.ToUInt32(upDownGfx.Value));
                    labelLog.Text += $"GFX Clockspeed: {Statuses[i - 1]}\n";
                    labelLog.Update();
                }
            }
            catch (Exception ex)
            {
                labelLog.Text += $"\nError while applying settings: {ex.Message}\n";
                return;
            }

            bool ApplyError = false;
            for (int j = 0; j < i; j++)
            {
                if (Statuses[j] != Smu.Status.OK)
                {
                    ApplyError = true;
                }
            }

            if (ApplyError)
            {
                labelLog.Text += "\nError while applying settings.\n";
            }
            else
            {
                labelLog.Text += "\nSettings applied successfully.\n";
            }

            // Keep CurrentSettings.json synchronized for Smart Reapply
            UpdateCurrentSettings();
        }

        //Updates the CurrentSettings so that changes will persist when smart re-apply is being used
        private void UpdateCurrentSettings()
        {
            try
            {
                PowerSetting CurrentSetting = new PowerSetting(PMTableVersion);
                CurrentSetting.Name = "Current Settings";
                CurrentSetting.SmartReapply = checkSmartReapply.Checked;
                CurrentSetting.StapmLimit = Convert.ToUInt32(upDownStapmLimit.Value * 1000);
                CurrentSetting.FastLimit = Convert.ToUInt32(upDownFastLimit.Value * 1000);
                CurrentSetting.SlowLimit = Convert.ToUInt32(upDownSlowLimit.Value * 1000);
                CurrentSetting.SlowTime = Convert.ToUInt32(upDownSlowTime.Value);
                CurrentSetting.StapmTime = Convert.ToUInt32(upDownStapmTime.Value);
                CurrentSetting.TctlTemp = Convert.ToUInt32(upDownTctlTemp.Value);
                CurrentSetting.CurrentLimit = Convert.ToUInt32(upDownCurrentLimit.Value * 1000);
                CurrentSetting.MaxCurrentLimit = Convert.ToUInt32(upDownMaxCurrentLimit.Value * 1000);
                CurrentSetting.SstLimit = Convert.ToUInt32(upDownSttLimit.Value * 256);
                CurrentSetting.GfxClk = checkBoxGfx.Checked ? Convert.ToUInt32(upDownGfx.Value) : 0;

                CurrentSetting.ApplyStapmLimit = checkStapmLimit.Checked;
                CurrentSetting.ApplyFastLimit = checkFastLimit.Checked;
                CurrentSetting.ApplySlowLimit = checkSlowLimit.Checked;
                CurrentSetting.ApplySlowTime = checkSlowTime.Checked;
                CurrentSetting.ApplyStapmTime = checkStapmTime.Checked;
                CurrentSetting.ApplyTctlTemp = checkTctlTemp.Checked;
                CurrentSetting.ApplyCurrentLimit = checkCurrentLimit.Checked;
                CurrentSetting.ApplyMaxCurrentLimit = checkMaxCurrentLimit.Checked;
                CurrentSetting.ApplySstLimit = checkSttLimit.Checked;
                CurrentSetting.ApplyGfxClk = checkBoxGfx.Checked;

                string json = JsonConvert.SerializeObject(CurrentSetting);
                using (var fs = new FileStream("CurrentSettings.json", FileMode.Create, FileAccess.Write, FileShare.Read))
                using (var sw = new StreamWriter(fs, Encoding.UTF8))
                {
                    sw.Write(json);
                }
            }
            catch (Exception)
            {
                // Ignore transient write errors
            }
        }

        private void checkMaxCurrentLimit_CheckedChanged(object sender, EventArgs e)
        {
            upDownMaxCurrentLimit.Enabled = checkMaxCurrentLimit.Checked;
        }

        private void upDownSlowLimit_ValueChanged(object sender, EventArgs e)
        {
            if (IsLoadingValues) return;
            if (upDownFastLimit.Value < upDownSlowLimit.Value)
            {
                upDownFastLimit.Value = upDownSlowLimit.Value;
            }
            if (upDownSlowLimit.Value < upDownStapmLimit.Value)
            {
                upDownStapmLimit.Value = upDownSlowLimit.Value;
                upDownStapmLimit_ValueChanged(sender, e);
            }
        }

        private void upDownStapmLimit_ValueChanged(object sender, EventArgs e)
        {
            if (IsLoadingValues) return;
            if (upDownFastLimit.Value < upDownStapmLimit.Value)
            {
                upDownFastLimit.Value = upDownStapmLimit.Value;
            }
            if (upDownSlowLimit.Value < upDownStapmLimit.Value)
            {
                upDownSlowLimit.Value = upDownStapmLimit.Value;
            }
        }

        private void upDownSlowTime_ValueChanged(object sender, EventArgs e)
        {
        }

        private void upDownStapmTime_ValueChanged(object sender, EventArgs e)
        {
        }

        private void upDownCurrentLimit_ValueChanged(object sender, EventArgs e)
        {
            if (IsLoadingValues) return;
            if (upDownCurrentLimit.Value > upDownMaxCurrentLimit.Value)
            {
                upDownMaxCurrentLimit.Value = upDownCurrentLimit.Value;
            }
        }

        private void upDownMaxCurrentLimit_ValueChanged(object sender, EventArgs e)
        {
            if (IsLoadingValues) return;
            if (upDownCurrentLimit.Value > upDownMaxCurrentLimit.Value)
            {
                upDownCurrentLimit.Value = upDownMaxCurrentLimit.Value;
            }
        }

        private void checkMinimizeToTray_CheckedChanged(object sender, EventArgs e)
        {
        }

        private void notifyIconRMT_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            Show();
            this.WindowState = FormWindowState.Normal;
            notifyIconRMT.Visible = false;
        }

        private void monitoringTextBox_TextChanged(object sender, EventArgs e)
        {
        }

        private void ShowSensors_Click_1(object sender, EventArgs e)
        {
            checkShowSensors.Checked = true;
        }

        private void checkSlowLimit_CheckedChanged(object sender, EventArgs e)
        {
            upDownSlowLimit.Enabled = checkSlowLimit.Checked;
        }

        private void checkFastLimit_CheckedChanged(object sender, EventArgs e)
        {
            upDownFastLimit.Enabled = checkFastLimit.Checked;
        }

        private void numericUpDown1_ValueChanged(object sender, EventArgs e)
        {
            if (IsLoadingValues) return;
            if (upDownFastLimit.Value < upDownSlowLimit.Value)
            {
                upDownSlowLimit.Value = upDownFastLimit.Value;
            }
            if (upDownFastLimit.Value < upDownStapmLimit.Value)
            {
                upDownStapmLimit.Value = upDownFastLimit.Value;
                upDownStapmLimit_ValueChanged(sender, e);
            }
        }

        private void panel2_Paint(object sender, PaintEventArgs e)
        {
        }

        private void buttonSaveSettings_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog saveFileDialog1 = new SaveFileDialog())
            {
                saveFileDialog1.Filter = "Renoir Mobile Tuning Setting files (*.rmts)|*.rmts|All files (*.*)|*.*";
                saveFileDialog1.FilterIndex = 1;
                saveFileDialog1.RestoreDirectory = true;

                if (saveFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        using (Stream myStream = saveFileDialog1.OpenFile())
                        {
                            if (myStream != null)
                            {
                                PowerSetting CurrentSetting = new PowerSetting(PMTableVersion);
                                CurrentSetting.Name = Path.GetFileNameWithoutExtension(saveFileDialog1.FileName);

                                CurrentSetting.StapmLimit = Convert.ToUInt32(upDownStapmLimit.Value * 1000);
                                CurrentSetting.FastLimit = Convert.ToUInt32(upDownFastLimit.Value * 1000);
                                CurrentSetting.SlowLimit = Convert.ToUInt32(upDownSlowLimit.Value * 1000);
                                CurrentSetting.SlowTime = Convert.ToUInt32(upDownSlowTime.Value);
                                CurrentSetting.StapmTime = Convert.ToUInt32(upDownStapmTime.Value);
                                CurrentSetting.TctlTemp = Convert.ToUInt32(upDownTctlTemp.Value);
                                CurrentSetting.CurrentLimit = Convert.ToUInt32(upDownCurrentLimit.Value * 1000);
                                CurrentSetting.MaxCurrentLimit = Convert.ToUInt32(upDownMaxCurrentLimit.Value * 1000);
                                CurrentSetting.SstLimit = Convert.ToUInt32(upDownSttLimit.Value * 256);
                                CurrentSetting.GfxClk = checkBoxGfx.Checked ? Convert.ToUInt32(upDownGfx.Value) : 0;
                                CurrentSetting.SmartReapply = checkSmartReapply.Checked;

                                CurrentSetting.ApplyStapmLimit = checkStapmLimit.Checked;
                                CurrentSetting.ApplyFastLimit = checkFastLimit.Checked;
                                CurrentSetting.ApplySlowLimit = checkSlowLimit.Checked;
                                CurrentSetting.ApplySlowTime = checkSlowTime.Checked;
                                CurrentSetting.ApplyStapmTime = checkStapmTime.Checked;
                                CurrentSetting.ApplyTctlTemp = checkTctlTemp.Checked;
                                CurrentSetting.ApplyCurrentLimit = checkCurrentLimit.Checked;
                                CurrentSetting.ApplyMaxCurrentLimit = checkMaxCurrentLimit.Checked;
                                CurrentSetting.ApplySstLimit = checkSttLimit.Checked;
                                CurrentSetting.ApplyGfxClk = checkBoxGfx.Checked;

                                string JsonString = JsonConvert.SerializeObject(CurrentSetting);
                                byte[] bytes = Encoding.UTF8.GetBytes(JsonString);
                                myStream.Write(bytes, 0, bytes.Length);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Failed to save settings:\n" + ex.Message, "Save Error");
                    }
                }
            }
        }

        private void buttonLoadSettings_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Filter = "Renoir Mobile Tuning Setting files (*.rmts)|*.rmts|All files (*.*)|*.*";
                openFileDialog.FilterIndex = 1;
                openFileDialog.RestoreDirectory = true;

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        string FileContent;
                        using (var fileStream = openFileDialog.OpenFile())
                        using (StreamReader reader = new StreamReader(fileStream))
                        {
                            FileContent = reader.ReadToEnd();
                        }

                        PowerSetting CurrentSetting = JsonConvert.DeserializeObject<PowerSetting>(FileContent);
                        if (CurrentSetting == null)
                        {
                            MessageBox.Show("The selected settings file is empty or invalid.", "Load Error");
                            return;
                        }

                        IsLoadingValues = true;
                        try
                        {
                            SetNumericValueSafe(upDownFastLimit, (decimal)CurrentSetting.FastLimit / 1000m);
                            SetNumericValueSafe(upDownSlowLimit, (decimal)CurrentSetting.SlowLimit / 1000m);
                            SetNumericValueSafe(upDownStapmLimit, (decimal)CurrentSetting.StapmLimit / 1000m);
                            SetNumericValueSafe(upDownSlowTime, CurrentSetting.SlowTime);
                            SetNumericValueSafe(upDownStapmTime, CurrentSetting.StapmTime);
                            SetNumericValueSafe(upDownTctlTemp, CurrentSetting.TctlTemp);
                            SetNumericValueSafe(upDownCurrentLimit, (decimal)CurrentSetting.CurrentLimit / 1000m);
                            SetNumericValueSafe(upDownMaxCurrentLimit, (decimal)CurrentSetting.MaxCurrentLimit / 1000m);
                            if (CurrentSetting.SstLimit > 0)
                            {
                                SetNumericValueSafe(upDownSttLimit, (decimal)CurrentSetting.SstLimit / 256m);
                            }
                            if (CurrentSetting.GfxClk > 0)
                            {
                                SetNumericValueSafe(upDownGfx, CurrentSetting.GfxClk);
                                checkBoxGfx.Checked = CurrentSetting.ApplyGfxClk;
                            }
                        }
                        finally
                        {
                            IsLoadingValues = false;
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Failed to load settings file:\n" + ex.Message, "Load Error");
                    }
                }
            }
        }

        private void checkShowSensors_CheckedChanged(object sender, EventArgs e)
        {
            UpdateCurrentSettings();

            if (checkShowSensors.Checked)
            {
                if (MonitorForm == null || MonitorForm.IsDisposed)
                {
                    MonitorForm = new SystemMonitor();
                    MonitorForm.FormClosed += (s, args) =>
                    {
                        MonitorForm = null;
                        if (!IsDisposed)
                        {
                            checkSmartReapply.Checked = false;
                            checkShowSensors.Enabled = true;
                            checkShowSensors.Checked = false;
                        }
                    };
                    MonitorForm.Show(this);
                }
                else
                {
                    MonitorForm.Focus();
                }
            }
            else
            {
                if (MonitorForm != null && !MonitorForm.IsDisposed)
                {
                    MonitorForm.Close();
                    MonitorForm = null;
                }
            }
        }

        private void checkSmartReapply_CheckedChanged(object sender, EventArgs e)
        {
            UpdateCurrentSettings();
            if (checkSmartReapply.Checked)
            {
                if (checkShowSensors.Checked)
                {
                    checkShowSensors.Enabled = false;
                }
                else
                {
                    checkShowSensors.Checked = true;
                    checkShowSensors.Enabled = false;
                }
            }
            else
            {
                checkShowSensors.Enabled = true;
            }
        }

        private void linkDiscord_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://discord.gg/EBC3zRg") { UseShellExecute = true });
        }

        private void linkPayPal_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://www.paypal.me/KeatonBlomquist") { UseShellExecute = true });
        }

        private void linkGitHub_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://github.com/sbski/Renoir-Mobile-Tuning") { UseShellExecute = true });
        }

        private void linkTwitter_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://twitter.com/KeatonBlomquist") { UseShellExecute = true });
        }

        private void linkCtr_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://www.guru3d.com/files-details/clocktuner-for-ryzen-download.html") { UseShellExecute = true });
        }

        private void Presets_Click(object sender, EventArgs e)
        {
        }

        private void upDownSstLimit_ValueChanged(object sender, EventArgs e)
        {
        }

        private void checkSstLimit_CheckedChanged(object sender, EventArgs e)
        {
            upDownSttLimit.Enabled = checkSttLimit.Checked;
        }

        private async void button1_Click(object sender, EventArgs e)
        {
            try
            {
                await StartTuning(sender, e);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cinebench auto-tuning failed:\n" + ex.Message, "Auto-Tuning Error");
            }
        }

        private async Task StartTuning(object sender, EventArgs e)
        {
            upDownFastLimit.Enabled = false;
            upDownSlowLimit.Enabled = false;
            upDownStapmLimit.Enabled = false;
            upDownSlowTime.Enabled = false;
            upDownStapmTime.Enabled = false;
            upDownTctlTemp.Enabled = false;
            upDownCurrentLimit.Enabled = false;
            upDownMaxCurrentLimit.Enabled = false;
            upDownSttLimit.Enabled = false;

            checkFastLimit.Enabled = false;
            checkSlowLimit.Enabled = false;
            checkStapmLimit.Enabled = false;
            checkSlowTime.Enabled = false;
            checkStapmTime.Enabled = false;
            checkTctlTemp.Enabled = false;
            checkCurrentLimit.Enabled = false;
            checkMaxCurrentLimit.Enabled = false;
            checkSttLimit.Enabled = false;

            ApplySettings.Enabled = false;
            buttonSaveSettings.Enabled = false;
            buttonLoadSettings.Enabled = false;
            checkSmartReapply.Enabled = false;

            try
            {
                upDownFastLimit.Value = 100;
                upDownSlowLimit.Value = 100;
                upDownStapmLimit.Value = 100;

                UInt32 CooldownTime = 90000;

                //remove power limits
                ApplySettings_Click_1(sender, e);

                PowerDraw = new List<float>();
                CbResult = 0;

                labelCinebenchValues.Text = "Running first pass.";
                labelCinebenchValues.Update();

                int PowerScore = await CB20_func();

                //Set cooldown power limits
                upDownFastLimit.Value = 10;
                upDownFastLimit.Update();
                upDownSlowLimit.Value = upDownFastLimit.Value;
                upDownStapmLimit.Value = upDownFastLimit.Value;

                //Update settings
                ApplySettings_Click_1(sender, e);

                for (int i = 0; i < CooldownTime; i += 1000)
                {
                    labelCinebenchValues.Text = $"In cooldown - {i:D}\n{PowerScore:D}";
                    labelCinebenchValues.Update();
                    await Task.Delay(1000);
                }

                //Boost power limit calculation
                if (PowerDraw.Count > 0)
                {
                    float avgPower = PowerDraw.Average();
                    SetNumericValueSafe(upDownFastLimit, avgPower, 25);
                    upDownFastLimit.Update();
                    SetNumericValueSafe(upDownSlowLimit, avgPower, 25);
                    SetNumericValueSafe(upDownStapmLimit, avgPower, 25);
                }

                //Update settings
                ApplySettings_Click_1(sender, e);
                await Task.Delay(500);

                //Reset PowerDraw list
                PowerDraw = new List<float>();

                labelCinebenchValues.Text = $"Running second pass.\n{PowerScore:D}";
                labelCinebenchValues.Update();

                //Get TunedScore
                int TunedScore = await CB20_func();

                await Task.Delay(2000);

                labelCinebenchValues.Text = $"Done.\n{PowerScore:D}\n{TunedScore:D}";
                labelCinebenchValues.Update();
            }
            finally
            {
                checkFastLimit_CheckedChanged(sender, e);
                checkSlowLimit_CheckedChanged(sender, e);
                checkStapmLimit_CheckedChanged(sender, e);
                checkSlowTime_CheckedChanged(sender, e);
                checkStapmTime_CheckedChanged(sender, e);
                checkTctlTemp_CheckedChanged(sender, e);
                checkCurrentLimit_CheckedChanged(sender, e);
                checkMaxCurrentLimit_CheckedChanged(sender, e);
                checkSstLimit_CheckedChanged(sender, e);

                checkFastLimit.Enabled = true;
                checkSlowLimit.Enabled = true;
                checkStapmLimit.Enabled = true;
                checkSlowTime.Enabled = true;
                checkStapmTime.Enabled = true;
                checkTctlTemp.Enabled = true;
                checkCurrentLimit.Enabled = true;
                checkMaxCurrentLimit.Enabled = true;
                checkSttLimit.Enabled = true;

                ApplySettings.Enabled = true;
                buttonSaveSettings.Enabled = true;
                buttonLoadSettings.Enabled = true;
                checkSmartReapply.Enabled = true;
            }
        }

        public string getCurrentCpuUsage()
        {
            return cpuCounter.NextValue() + "%";
        }

        private async Task<int> CB20_func()
        {
            bool token = true;
            string cbDir = Path.Combine(Directory.GetCurrentDirectory(), "CB20");
            string cbExe = Path.Combine(cbDir, "Cinebench.exe");
            if (!File.Exists(cbExe))
            {
                throw new FileNotFoundException("Cinebench R20 executable not found at: " + cbExe);
            }

            string logPath = Path.Combine(Directory.GetCurrentDirectory(), "CBlog.log");
            string str = "g_CinebenchCpuXTest=true g_logFile=\"" + logPath + "\"";

            using (Smu cbSmu = new Smu(false))
            using (cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total"))
            {
                cbSmu.Initialize();

                Process CB20process = new Process()
                {
                    StartInfo = new ProcessStartInfo()
                    {
                        WorkingDirectory = cbDir,
                        FileName = cbExe,
                        Verb = "runas",
                        Arguments = str,
                        UseShellExecute = true
                    }
                };
                CB20process.Start();

                foreach (Process process in Process.GetProcessesByName("Cinebench"))
                {
                    try { process.PriorityClass = ProcessPriorityClass.AboveNormal; } catch (Exception) { }
                }

                await Task.Delay(5000);

                do
                {
                    Args = new UInt32[6];
                    float CpuUsage = cpuCounter.NextValue();
                    if (CpuUsage < 65.0 && Process.GetProcesses(".").Count(p => p.ProcessName.Contains("Cinebench")) == 0)
                        token = false;
                    if (CpuUsage > 90f && Address != 0)
                    {
                        cbSmu.SendPsmu(0x65, ref Args);
                        PowerDraw.Add(Smu.ReadFloat(Address, 0x26));
                    }

                    await Task.Delay(1000);
                }
                while (token);
            }

            await Task.Delay(500);
            labelCinebenchValues.Text = "";

            try
            {
                string input = File.ReadAllText(logPath, Encoding.ASCII);
                foreach (Match match in Regex.Matches(input, @"CB\s+(\d+)", RegexOptions.IgnoreCase))
                {
                    CbResult = int.Parse(match.Groups[1].Value);
                }

                File.Delete(logPath);
                await Task.Delay(500);

                return CbResult;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Cinebench result error");
                return 0;
            }
        }

        private void checkBoxGfx_CheckedChanged(object sender, EventArgs e)
        {
            upDownGfx.Enabled = checkBoxGfx.Checked;
        }

        private void labelBclk_Click(object sender, EventArgs e)
        {
        }

        private void numericBclk_ValueChanged(object sender, EventArgs e)
        {
            if (!InpOutAvailable)
            {
                return;
            }

            try
            {
                RwMmioAmd MMIO = new RwMmioAmd();
                MMIO.SetBclk(Convert.ToDouble(numericBclk.Value));
                labelCurBclk.Text = Convert.ToDouble(numericBclk.Value).ToString("F2") + " MHz";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to set BCLK:\n" + ex.Message, "BCLK Error");
            }
        }

        private void numericUpDownCDS_ValueChanged(object sender, EventArgs e)
        {
        }

        private void upDownGfx_ValueChanged(object sender, EventArgs e)
        {
        }
    }
}
