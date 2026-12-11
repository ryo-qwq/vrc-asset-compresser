using System;
using System.Globalization;

namespace VrcAssetCompresser.Core
{
    public static class FormatUtils
    {
        private static readonly string[] SizeUnits = { "B", "KB", "MB", "GB", "TB" };

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0)
            {
                return "-" + FormatBytes(-bytes);
            }

            double value = bytes;
            int unitIndex = 0;
            while (value >= 1024.0 && unitIndex < SizeUnits.Length - 1)
            {
                value /= 1024.0;
                unitIndex++;
            }

            if (unitIndex == 0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0} {1}", bytes, SizeUnits[0]);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0:0.##} {1}", value, SizeUnits[unitIndex]);
        }

        public static double CalculateReductionPercent(long originalBytes, long compressedBytes)
        {
            if (originalBytes <= 0)
            {
                return 0.0;
            }

            long saved = originalBytes - compressedBytes;
            return (saved * 100.0) / originalBytes;
        }
    }
}
