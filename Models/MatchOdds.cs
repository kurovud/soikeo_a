using System.Collections.Generic;

namespace SoiKeoApp.Models
{
    public class MatchOdds
    {
        public string MatchId { get; set; }
        public string GroupId { get; set; }
        public string HomeTeam { get; set; }
        public string AwayTeam { get; set; }
        public string League { get; set; }
        public string Status { get; set; } // Live, Scheduled
        public string MatchTime { get; set; }
        
        // Key is Source name ("SABA", "CMD", "UG")
        public Dictionary<string, OddsDetail> OddsBySource { get; set; } = new Dictionary<string, OddsDetail>();
    }
}
