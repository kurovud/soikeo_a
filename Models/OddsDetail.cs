using System;

namespace SoiKeoApp.Models
{
    public class OddsDetail
    {
        // Full Time Handicap (Cả trận - Handicap)
        public string HandicapLine { get; set; }   // Ví dụ: "0.5/1" hoặc "0.5"
        public decimal? HomeValue { get; set; }     // Tỷ lệ Malay của Home
        public decimal? AwayValue { get; set; }     // Tỷ lệ Malay của Away

        // Full Time Over/Under (Cả trận - Tài Xỉu)
        public string OverUnderLine { get; set; }  // Ví dụ: "2.5" hoặc "2.5/3"
        public decimal? OverValue { get; set; }     // Tỷ lệ Malay của Over (Tài)
        public decimal? UnderValue { get; set; }    // Tỷ lệ Malay của Under (Xỉu)

        // First Half Handicap (Hiệp 1 - Handicap)
        public string FhHandicapLine { get; set; } // Ví dụ: "0.25"
        public decimal? FhHomeValue { get; set; }
        public decimal? FhAwayValue { get; set; }

        // First Half Over/Under (Hiệp 1 - Tài Xỉu)
        public string FhOverUnderLine { get; set; }
        public decimal? FhOverValue { get; set; }
        public decimal? FhUnderValue { get; set; }

        // FT 1X2 (Châu Âu Cả Trận)
        public decimal? Ft1X2Home { get; set; }
        public decimal? Ft1X2Draw { get; set; }
        public decimal? Ft1X2Away { get; set; }

        // FH 1X2 (Châu Âu Hiệp 1)
        public decimal? Fh1X2Home { get; set; }
        public decimal? Fh1X2Draw { get; set; }
        public decimal? Fh1X2Away { get; set; }

        public string Source { get; set; }          // SABA, CMD, UG
        public string GroupId { get; set; }         // Lưu groupid của trận đấu
        public DateTime UpdateTime { get; set; }
    }
}
