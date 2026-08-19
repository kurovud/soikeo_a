# Cấu hình Class HTML SABA Sports

Tài liệu này định nghĩa ánh xạ giữa các CSS Class trong DOM của sảnh SABA Sports và các trường dữ liệu tương ứng trong phần mềm.

## Cấu trúc và Selectors

* **Khung chứa 1 trận đấu**: `.c-match`
* **Tên đội bóng**: `.c-match__team .c-team-name`
  - Đội 1 (Home Team): Phần tử thứ 1 tìm thấy.
  - Đội 2 (Away Team): Phần tử thứ 2 tìm thấy.
* **Số bàn thắng (Score)**: `.c-match__team .c-scoreboard .c-text-total`
  - Điểm đội 1: Phần tử thứ 1 tìm thấy.
  - Điểm đội 2: Phần tử thứ 2 tìm thấy.
* **Cột tỷ lệ cược**: `.c-bettype-col.c-has-goal`
  - Đi kèm thuộc tính `data-bt` tương ứng từng loại cược:
    - `data-bt="1"`: Cược chấp toàn trận (Handicap Full Time).
    - `data-bt="3"`: Tài xỉu toàn trận (Over/Under Full Time).
    - `data-bt="5"`: 1x2 toàn trận (1X2 Full Time).
    - `data-bt="2"`: Chẵn lẻ toàn trận (Odd/Even Full Time).
    - `data-bt="461"`: Đội nhà Tài Xỉu (Home Team Over/Under).
    - `data-bt="462"`: Đội khách Tài Xỉu (Away Team Over/Under).
  - Cấu trúc nút cược bên trong cột `.c-bettype-col`:
    - **Tỷ lệ chấp / Tài Xỉu (Line)**: `.c-text-goal` (Nằm trong nút odds đầu tiên).
    - **Điểm ăn (Odds value)**: `.c-odds` (Mỗi nút odds có một thẻ `.c-odds`).

## Cấu trúc DOM mẫu tham chiếu thực tế

```html
<div class="c-match" data-match-id="saba_1">
    <!-- Đội 1 -->
    <div class="c-match__team">
        <span class="c-team-name">Gimnasia Mendoza</span>
        <div class="c-scoreboard">
            <span class="c-text-total">3</span>
        </div>
    </div>
    <!-- Đội 2 -->
    <div class="c-match__team">
        <span class="c-team-name">Talleres Cordoba</span>
        <div class="c-scoreboard">
            <span class="c-text-total">0</span>
        </div>
    </div>

    <!-- Cột cược chấp toàn trận (Handicap) -->
    <div class="c-bettype-col c-has-goal" data-bt="1">
        <div class="c-odds-button">
            <span class="c-text-goal">0/0.5</span>
            <span class="c-odds">1.31</span> <!-- Odds Home -->
        </div>
        <div class="c-odds-button">
            <span class="c-odds">0.48</span> <!-- Odds Away -->
        </div>
    </div>

    <!-- Cột tài xỉu toàn trận (O/U) -->
    <div class="c-bettype-col c-has-goal" data-bt="3">
        <div class="c-odds-button">
            <span class="c-text-goal">3.5</span>
            <span class="c-odds">0.96</span> <!-- Odds Over -->
        </div>
        <div class="c-odds-button">
            <span class="c-odds">0.86</span> <!-- Odds Under -->
        </div>
    </div>
</div>
```
