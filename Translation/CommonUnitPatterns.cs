using System.Text.RegularExpressions;

namespace CUTranslator.Translation
{
    internal static class CommonUnitPatterns
    {
        private const string UnitAtom =
            @"(?:mm\s*Hg|cm\s*H2O|mm\s*H2O|fl\s*oz|nmi|mph|kph|rpm|bpm|bps|kbps|Mbps|Gbps|" +
            @"kWh|MWh|Wh|eV|keV|MeV|GeV|kcal|cal|BTU|hp|psi|atm|torr|bar|" +
            @"mEq|mmol|mol|IU|mIU|dL|cL|μL|µL|" +
            @"KiB|MiB|GiB|TiB|PiB|KB|MB|GB|TB|PB|EB|ZB|YB|kb|Mb|Gb|Tb|Pb|Eb|Zb|Yb|" +
            @"acre|gal|qt|pt|cup|tbsp|tsp|lbs|lb|oz|yd|ft|in|mi|st|" +
            @"°C|°F|°K|℃|℉|‰|ppm|ppb|" +
            @"(?:[YZEPTGMkhdcmunpfazy]|[µμ])?(?:cd|Hz|Pa|N|J|W|C|V|F|Ω|Ohm|S|Wb|T|H|lm|lx|Bq|Gy|Sv|kat|rad|sr|L|l|m|s|g|A|K)|" +
            @"B|bit|bits|byte|bytes|%|h|min|sec|hr|wk|mo|yr)";

        internal const string ProtectedUnitTokenPattern =
            @"(?<![\p{L}])(?:mm\s*Hg|cm\s*H2O|mm\s*H2O|fl\s*oz|km/h|m/s|ft/s|mph|kph|" +
            @"rpm|bpm|bps|kbps|Mbps|Gbps|kWh|MWh|Wh|eV|keV|MeV|GeV|kcal|cal|BTU|" +
            @"mEq|mmol|IU|mIU|μL|µL|mm|cm|km|nm|μm|µm|kg|mg|μg|µg|lb|lbs|oz|yd|ft|mi|" +
            @"psi|atm|torr|kPa|MPa|hPa|mbar|bar|°C|°F|°K|℃|℉|Hz|kHz|MHz|GHz|dB|dBm|" +
            @"mA|kA|mV|kV|MW|kW|MW|mW|MB|GB|TB|PB|KiB|MiB|GiB|TiB|ppm|ppb)(?![\p{L}])";

        internal const string MeasurementPattern =
            @"(?<![\p{L}\d])[-+]?\d+(?:[.,]\d+)?(?:\s*[-–]\s*[-+]?\d+(?:[.,]\d+)?)?\s*" +
            UnitAtom +
            @"(?:\s*(?:/|·|⋅|\*)\s*" + UnitAtom + @")*(?:\s*(?:\^?[23]|[²³]))?(?![\p{L}\d])";

        private static readonly Regex MeasurementRegex = new Regex(
            MeasurementPattern,
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex StandaloneUnitRegex = new Regex(
            @"^\s*" + UnitAtom +
            @"(?:\s*(?:/|·|⋅|\*)\s*" + UnitAtom + @")*(?:\s*(?:\^?[23]|[²³]))?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string RemoveMeasurements(string text)
        {
            return MeasurementRegex.Replace(text, " ");
        }

        public static bool IsStandaloneUnit(string text)
        {
            return StandaloneUnitRegex.IsMatch(text);
        }
    }
}
