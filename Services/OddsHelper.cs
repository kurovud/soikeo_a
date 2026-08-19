using System.Collections.Generic;

namespace SoiKeoApp.Services
{
    public static class OddsHelper
    {
        /// <summary>
        /// So sánh các tỷ lệ kèo Malay và tìm ra sảnh có kèo tốt nhất.
        /// Theo nguyên tắc kèo Malay: tỷ lệ dương tốt hơn tỷ lệ âm, và giá trị đại số lớn hơn là tốt hơn.
        /// Ví dụ: +0.95 > +0.85 > -0.80 > -0.90
        /// </summary>
        public static string GetBestSource(decimal? sabaVal, decimal? cmdVal, decimal? ugVal)
        {
            decimal maxVal = -999.00m;
            string bestSource = null;

            if (sabaVal.HasValue && sabaVal.Value > maxVal)
            {
                maxVal = sabaVal.Value;
                bestSource = "SABA";
            }
            if (cmdVal.HasValue && cmdVal.Value > maxVal)
            {
                maxVal = cmdVal.Value;
                bestSource = "CMD";
            }
            if (ugVal.HasValue && ugVal.Value > maxVal)
            {
                maxVal = ugVal.Value;
                bestSource = "UG";
            }

            return bestSource;
        }

        /// <summary>
        /// Định dạng tỷ lệ kèo hiển thị dạng chuỗi.
        /// </summary>
        public static string FormatOdds(decimal? odds)
        {
            if (!odds.HasValue) return "-";
            return odds.Value >= 0 ? $"+{odds.Value:F2}" : $"{odds.Value:F2}";
        }
    }
}
