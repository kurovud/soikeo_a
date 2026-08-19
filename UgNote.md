# Cấu hình Class HTML UG Sports

# Ánh Xạ HTML & Class Sàn UG Sports (United Gaming)

## 1. Bảng Dữ Liệu & Dòng Trận Đấu
- **Table / Container:** `table.ug-table` hoặc `.ug-match-list`
- **Match row:** `<tr class="ug-match" data-league="...">`
- **Thời gian trận đấu:** `<span class="ug-time">`
- **Trạng thái Live:** Kiểm tra text chứa `Live` hoặc class `ug-live`.

---

## 2. Thông Tin Đội Bóng & Giải Đấu
- **Giải đấu:** Thuộc tính `data-league` hoặc `<span class="ug-league">`
- **Đội Nhà (Home Team):** `<div class="ug-home">`
- **Đội Khách (Away Team):** `<div class="ug-away">`

---

## 3. Ánh Xạ Kèo Cả Trận (Full Time - FT)
### A. FT Cược Chấp (Handicap Cả Trận)
- **Tỷ lệ chấp (Line):** `<span class="ug-hdp-line">`
- **Home Odds:** `<span class="ug-hdp-home">`
- **Away Odds:** `<span class="ug-hdp-away">`

### B. FT Tài Xỉu (Over/Under Cả Trận)
- **Tỷ lệ tài xỉu (Line):** `<span class="ug-ou-line">`
- **Over Odds:** `<span class="ug-ou-over">`
- **Under Odds:** `<span class="ug-ou-under">`

### C. FT 1X2 (Châu Âu Cả Trận)
- **Home / Draw / Away:** `<span class="ug-1x2-home">`, `<span class="ug-1x2-draw">`, `<span class="ug-1x2-away">`

---

## 4. Ánh Xạ Kèo Hiệp 1 (First Half - 1H)
### A. 1H Cược Chấp (Handicap Hiệp 1)
- **Tỷ lệ chấp (Line):** `<span class="ug-fh-hdp-line">`
- **Home Odds:** `<span class="ug-fh-hdp-home">`
- **Away Odds:** `<span class="ug-fh-hdp-away">`

### B. 1H Tài Xỉu (Over/Under Hiệp 1)
- **Tỷ lệ tài xỉu (Line):** `<span class="ug-fh-ou-line">`
- **Over Odds:** `<span class="ug-fh-ou-over">`
- **Under Odds:** `<span class="ug-fh-ou-under">`

### C. 1H 1X2 (Châu Âu Hiệp 1)
- **Home / Draw / Away:** `<span class="ug-fh-1x2-home">`, `<span class="ug-fh-1x2-draw">`, `<span class="ug-fh-1x2-away">`

---

## Quy trình xử lý WebView2 của UG:
1. Load **Target URL** trên `WebView2`.
2. Nếu trang đăng nhập xuất hiện, điền **Username** và **Password** rồi click button `submit` (hoặc button Đăng nhập).
3. Đợi 6 - 10 giây để JavaScript tải xong và render DOM / iframe sảnh UG.
4. Tìm thẻ `iframe` sảnh chính (nếu có).
5. Lấy toàn bộ HTML của DOM / iframe, bóc tách các thẻ `tr` / `div` trận đấu và trích xuất tỷ lệ cược tương ứng.
