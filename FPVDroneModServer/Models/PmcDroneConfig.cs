using System.Text.Json.Serialization;

namespace FPVDroneModServer.Models
{
    // config/pmcdrones.json (docs/pmc-strike-drones.md). The server writes it with these defaults when it isn't there.
    public class PmcDroneConfig
    {
        /// <summary>Percent of PMC bots that carry strike drones. 0 = none.</summary>
        [JsonPropertyName("chance")]
        public double Chance { get; set; } = 5;

        [JsonPropertyName("minLevel")]
        public int MinLevel { get; set; } = 15;

        /// <summary>Percent of those that carry a second drone.</summary>
        [JsonPropertyName("secondDroneChance")]
        public double SecondDroneChance { get; set; } = 30;
    }
}
