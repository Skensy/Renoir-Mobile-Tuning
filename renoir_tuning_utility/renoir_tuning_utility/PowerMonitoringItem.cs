using System;
using System.Runtime.InteropServices;

namespace renoir_tuning_utility
{
    public class PowerMonitoringItem
    {
        internal uint RawOffset;

        public string Offset { get; set; }
        public string Sensor { get; set; }
        public string Value { get; set; }
    }


}
