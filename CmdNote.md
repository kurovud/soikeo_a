# Cấu hình Class HTML CMD Sports

# Ánh Xạ HTML & Class Sàn CMD Sports

## 1. Bảng Dữ Liệu & Dòng Trận Đấu
- **Table container:** `table#tblData2`
- **Match row:** `<tr id="R_25219146" rt="2" mr="0" class="match display-match default-match match-odd" groupid="aa42c173-fd22-4b86-88bd-7460850d5c5c" leagueid="lg2_978" run="0" ...>`
- **Groupid:** `groupid="..."` (Mỗi trận có nhiều dòng cùng groupid, chỉ lấy thẻ `tr` đầu tiên).
- **Trạng thái Live:** `run="1"` hoặc `<span id="bot_..." class="live">Live</span>`.
- **Thời gian trận đấu:** `<span id="top_25219146">03:00</span>`.

---

## 2. Thông Tin Đội Bóng & Giải Đấu
- **Đội Nhà (Home Team):** `<span id="ht_25219146" class="red">Fenerbahce</span>`
- **Đội Khách (Away Team):** `<span id="at_25219146" class="blue">Olympique Lyonnais</span>`
- **Hòa:** `<span class="drawcss">Hòa</span>`
- **Mã giải đấu:** Thuộc tính `leagueid="lg2_978"` trên thẻ `tr`.

---

## 3. Ánh Xạ Kèo Cả Trận (Full Time - FT)
### A. FT 1X2 (Châu Âu Cả Trận)
- **Cột:** `<td class="Dbox_b4">` (không có class `bg-half`)
- **Container:** `<div id="x12d_25219146">`
- **Các giá trị (Thứ tự 3 thẻ `<a>`):**
  1. `1 (Home):` `<a href="..._One_Home" class="odds ...">2.03</a>`
  2. `2 (Away):` `<a href="..._Two_Away" class="odds ...">3.43</a>`
  3. `X (Draw):` `<a href="..._X_Home" class="odds ...">3.36</a>`

### B. FT Cược Chấp (Handicap Cả Trận)
- **Cột:** `<td class="Dbox_b2">`
- **Tỷ lệ chấp (Line):** `<b id="rbd_25219146">0.5<br></b>` -> Giá trị: `0.5`
- **Tỷ lệ ăn (Odds):** `<span id="hdpd_25219146">`
  1. `Home Odds:` `<a href="..._Hdp_Home" class="odds coRed">-0.97</a>`
  2. `Away Odds:` `<a href="..._Hdp_Away" class="odds coBlue">0.89</a>`

### C. FT Tài Xỉu (Over/Under Cả Trận)
- **Cột:** `<td class="Dbox_b3">` (không có class `bg-half`)
- **Tỷ lệ tài xỉu (Line):** `<b id="rboud_25219146">2.5/3<br>2.5/3<br></b>` -> Giá trị: `2.5/3`
- **Tỷ lệ ăn (Odds):** `<div id="oud_25219146">`
  1. `Over (Tài):` `<a href="..._Over_Home" class="odds coRed">-0.98</a>`
  2. `Under (Xỉu):` `<a href="..._Under_Away" class="odds coBlue">0.88</a>`

---

## 4. Ánh Xạ Kèo Hiệp 1 (First Half - 1H)
### A. 1H 1X2 (Châu Âu Hiệp 1)
- **Cột:** `<td class="Dbox_b4 bg-half">`
- **Container:** `<div id="x12d_100025219146">`
- **Các giá trị (Thứ tự 3 thẻ `<a>`):**
  1. `1 (Home):` `<a href="..._One_Home" class="odds ...">2.66</a>`
  2. `2 (Away):` `<a href="..._Two_Away" class="odds ...">3.65</a>`
  3. `X (Draw):` `<a href="..._X_Home" class="odds ...">2.21</a>`

### B. 1H Cược Chấp (Handicap Hiệp 1)
- **Cột:** `<td class="Dbox_b5 bg-half">`
- **Tỷ lệ chấp (Line):** `<b id="rbd_100025219146">0/0.5<br></b>` -> Giá trị: `0/0.5`
- **Tỷ lệ ăn (Odds):** `<span id="hdpd_100025219146">`
  1. `Home Odds:` `<a href="..._Hdp_Home" class="odds coRed">-0.91</a>`
  2. `Away Odds:` `<a href="..._Hdp_Away" class="odds coBlue">0.81</a>`

### C. 1H Tài Xỉu (Over/Under Hiệp 1)
- **Cột:** `<td class="Dbox_b3 bg-half">`
- **Tỷ lệ tài xỉu (Line):** `<b id="rboud_100025219146">1<br>1<br></b>` -> Giá trị: `1`
- **Tỷ lệ ăn (Odds):** `<div id="oud_100025219146">`
  1. `Over (Tài):` `<a href="..._Over_Home" class="odds coBlue">0.75</a>`
  2. `Under (Xỉu):` `<a href="..._Under_Away" class="odds coRed">-0.85</a>`

## Quy trình khởi tạo WebView2 và lấy DOM của CMD:
1. Load **Target URL** trên `WebView2`.
2. Đợi 6 giây để JavaScript tải xong và render DOM.
3. Tìm thẻ iframe có `id="mainFrame"`.
4. Lấy thuộc tính `src` của iframe điều hướng trực tiếp vào sảnh CMD.
5. Đợi 6 giây để sảnh tải xong bảng tỷ lệ cược.
6. Lấy toàn bộ HTML của DOM, tìm `table#tblData2` và trích xuất các `tr` theo `groupid`.


