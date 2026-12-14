# Game Design Document (GDD) — Float Market (Portrait Update)

> **Phiên bản tài liệu:** `v0.2.0` *(Đồng bộ trực tiếp từ mã nguồn hiện tại — đã triển khai Portrait, Tutorial tương tác theo bước, Thanh tiến trình Thủy triều, Sạp Hàng `Shop.unity` & Quà Ngày "Chợ Sớm Mỗi Ngày")*  
> **Release gốc:** `Float Market v0.1.0 — Phase 1` · `v0.1.1` Portrait · `v0.1.2` Interactive Tutorial & Tide Gauge · **Contributor:** `cuongnadev` (Cường Dev)

---

## 1. Tổng quan

| Hạng mục | Thông tin xác nhận trong dự án |
| :--- | :--- |
| **Tên game** | **Float Market** *(Chợ Nổi Miền Tây)* |
| **Phiên bản / Giai đoạn** | **`v0.2.0`** — Hoàn thiện **Hệ thống Kinh tế Soft Currency (`Xu Chợ Nổi`)**, **Sạp Hàng `Shop.unity` (Live 3D Stage + 4 Tab + 4 Model 3D mới)** và **Daily Rewards ("Chợ Sớm Mỗi Ngày")**, tiếp nối Interactive Tutorial & Tide Gauge (`v0.1.2`) |
| **Thể loại** | 3D *tick-based deterministic grid puzzle* (giải đố chiến thuật nối luồng sông nước theo nhịp rời rạc) |
| **Bố cục & Độ phân giải** | **Portrait (`1080×1920`, Expand CanvasScaler)** trên cả **Android** (`com.floatmarket.game`, API Level 22–34+) và **PC Standalone** (`540×960` cửa sổ cho phép resize để test nhiều tỉ lệ dọc như `9:16`, `20:9`, tablet `3:5`) *(iOS đang cấu hình trong `ProjectSettings`, [TODO: kiểm thử build trên máy iOS thật])* |
| **Đối tượng người chơi** | Người chơi yêu thích game giải đố thư giãn & tư duy sâu (*casual & puzzle fans*, tương tự *Railbound*, *Cosmic Express*, *Golf Peaks*, *Monument Valley*) |
| **Ngôn ngữ hỗ trợ** | Tiếng Việt (mặc định) & Tiếng Anh (toàn bộ comment/XML docs mã nguồn đã chuẩn hóa sang tiếng Anh) |

**Tóm tắt:** *Float Market* đưa người chơi vào vai người điều phối luồng ghe xuồng trên Chợ Nổi Miền Tây Nam Bộ theo góc nhìn dọc (**Portrait**), đặt luồng nước và Mỏ Neo trong giới hạn `Budget` để dẫn `1–3` ghe chở nông sản ghép bến vào Ghe Sỉ (`Mother`) ở phía Bắc (`+Z`) theo đúng thứ tự đơn hàng `1 → 2 → 3` giữa chu kỳ **Con Nước** (Nước Lớn / Nước Ròng) biến thiên theo từng màn.

---

## 2. Ý tưởng và trải nghiệm

### 2.1 Cảm xúc người chơi mục tiêu
- **Thư giãn, mộc mạc (*Cozy*):** Không tính giờ đếm ngược, không trừ điểm khi sai và cho phép giữ nguyên đường đã vẽ để tinh chỉnh lại tức thì (nút **Dừng** hoặc kéo ngược trực tiếp theo kiểu *LinkedIn Zip*).
- **Minh bạch, công bằng (*Zero RNG*):** Không có bất kỳ yếu tố ngẫu nhiên nào trong mô phỏng; người chơi nhẩm được chính xác trạng thái từng `tick` trước khi bấm chạy.
- **Thất bại dễ chịu (*Fail Forward*):** Khi ghe gặp sự cố, game tập trung phản hồi đa giác quan (rung camera nhẹ, lắc ghe, 2 vòng sóng đỏ, icon cảnh báo 3D Billboard tại `FailCell` và Toast giải thích lỗi ngay dưới Top HUD).

### 2.2 Điểm khác biệt (USP)
1. **Bản sắc Chợ Nổi Miền Tây Nam Bộ (Portrait View):** Toàn bộ bàn chơi xoay `90° CCW` ở tầng hiển thị (`GridCoords.Rotate90CCW = true`), đưa **Ghe Sỉ (`G`)** mang biển **"ĐÍCH" / "GOAL"** và cửa sông hướng lên phía Bắc (`+Z`) giống một dòng sông chảy dọc màn hình điện thoại; `1–3` ghe con mang màu tương phản và **cây bẹo** nông sản đặc trưng.
2. **Thủy triều theo nhịp `tick` (cả Chuẩn `2/4` lẫn Lệch Pha `2/6`, `3/6`):** Luật con nước tác động đồng thời lên hai chướng ngại đối nghịch (**Bãi Nông** chỉ qua lúc Nước Lớn vs **Gầm Cầu** chỉ chui lúc Nước Ròng), buộc người chơi kết hợp đường vòng hình học, **Mỏ Neo** (`2 tick` trễ), dùng chung 1 Mỏ Neo cho nhiều ghe, hoặc chia tách làn qua **Ngã 3 cố định / tự tạo**.
3. **Thao tác vẽ đường mượt & Đài Radio nổi 8 kênh:** Hỗ trợ kéo ngược rút liên tiếp nhiều ô không kẹt, cắt nhánh thừa trên màn 1 ghe, BFS tự vòng né bờ cát & cầu quay ngang, kết hợp bánh xe Radio nổi kiểu GTA cho phép phát nhạc nền Việt/Quốc tế hoặc nạp tối đa 3 file nhạc từ thiết bị.

---

## 3. Lối chơi

### 3.1 Luồng Scene & Core Loop 5 giai đoạn

Dự án vận hành trên **4 Scene** theo `EditorBuildSettings`: `Boot.unity` → `MainMenu.unity` ↔ `Shop.unity` / `Gameplay.unity` (nền mây 3 tầng `CloudTransition` quét dọc từ dưới lên phủ kín 100% màn hình và `AudioManager` tồn tại xuyên Scene qua `DontDestroyOnLoad`).

- **`MainMenu.unity`:** Bố trí `Panel_CoinCounter` ở góc trên-trái, cụm `Btn_Play` / `Btn_Levels` / `Btn_Shop` (chấm badge khi đủ Xu mua món mới) / `Btn_Daily` (chấm đỏ khi có quà chưa nhận), cùng popup `DailyRewardPopupUI` tự mở tối đa 1 lần/ngày sau khi qua màn `w1-01`.
- **`Shop.unity`:** Sân khấu Xem trước 3D trực tiếp (`ShopPreviewStage3D` dùng chung `CosmeticThemeApplier` với gameplay + nút đổi pha Nước Lớn / Nước Ròng) kết hợp 4 Tab danh mục (*Dòng Sông*, *Bộ Ghe*, *Cây Bẹo 3D*, *Hiệu Ứng*) và 18 mặt hàng JSON-driven (Zero Pay-to-Win — **không bán Hint**).

Trong `Gameplay.unity`, mỗi màn chơi vận hành theo **vòng lặp 5 giai đoạn**:
1. **Khởi tạo màn (`BoardBuilder3D.BuildLevel`):** Nạp JSON từ `Resources/Levels/`, áp dụng bộ cosmetic đang trang bị (`CosmeticThemeApplier` + `GameplayVFX.ApplyWakeVfxSpec`), dựng mặt sông, địa hình hướng dọc Portrait, khung bến `DockSlotMarker`, ghe con, Ghe Sỉ (`G`), tính khung Camera trực giao qua Cramer `2×2` nằm lọt trong vùng viewport an toàn giữa `TopHudBar` và `BottomHudBar` (đồng bộ cho `PortraitCameraController`), đặt pha triều `tick = 0` lên `TideProgressBarView`, và kích hoạt chuỗi Interactive Tutorial phù hợp theo tag cơ chế (`TutorialMechanicDetector` + `TutorialManager`).
2. **Pha Vẽ luồng & Điều khiển Góc nhìn (`PathDrawerInput` + `PathBoardEngine` + `PortraitCameraController`):** Người chơi chạm/kéo nối luồng trên ô nước trống (`.`), kéo ngược để rút gọn nhiều ô liên tiếp, bẻ cua tự cắt đuôi thừa (1 ghe) hoặc tạo Ngã 3 (nhiều ghe), thả Mỏ Neo lên luồng thẳng; đồng thời hỗ trợ Pinch-Zoom 2 ngón / cuộn chuột và kéo xem bàn chơi khi đã Zoom mà không cần đổi công cụ (từ vùng cát ngoài nước, nút Kéo Cam, kéo 2 ngón, chuột giữa hoặc `WASD`).
3. **Mô phỏng lõi tất định (`Simulation.Run`):** Khi bấm La bàn **Chạy** (hoặc `Space`), tầng `GheGame.Core` đóng gói `Placement` và chạy trọn vẹn toàn bộ ván chơi trong `< 1 ms`, trả về `RunResult` gồm danh sách `Frame`.
4. **Phát lại hoạt ảnh 3D (`GameplayRunner` + `PortraitCameraController`):** Nội suy mượt ghe trên trục `globalTau` qua nửa ô và cung tròn `R = 0.5` theo tiếp tuyến (hỗ trợ tua nhanh `2x`), nghiêng mạn vào cua (`curveBankAngle = 8.5°`), đổi màu/độ cao mặt sông và Bãi Nông theo triều, phát SFX triều trên kênh riêng `_tideSfxSource` (chỉ ở màn có `HasTideObstacles`), đồng thời camera tự thu phóng & bám cụm ghe chạy.
5. **Kết thúc lượt (`Won` / `Failed`):**
   - **Thắng (`Outcome.Won`):** Lưu tiến độ/sao (`GameSession`), Ghe Sỉ kéo cả đoàn rời bến về hướng Bắc (`+Z`, `PlayVictoryDepartureRoutine`), giữ nguyên `IsDeparting = true` để `CloudTransition` lập tức quét mây chuyển sang màn kế tiếp **không bị giật ngược camera**, hoặc mở `Panel_Victory` khi hoàn thành trọn bộ `18/18` màn (`w1-18`).
   - **Thua (`Outcome.Failed`):** Dừng âm thủy triều (`StopTideSfx`), kích hoạt rung camera, lắc ghe, 2 vòng sóng đỏ, icon cảnh báo 3D Billboard tại `FailCell` và Toast giải thích lỗi; người chơi bấm Dừng để chỉnh sửa tiếp trên luồng vừa vẽ.

### 3.2 Vòng lặp mô phỏng theo `tick` (7 bước bất biến — Không đổi Core)

Tại mỗi bước `tick` ($t \to t + 1$) trong `Simulation.Run`, toàn bộ các ghe (duyệt theo thứ tự `N` tăng dần `1 → 2 → 3`) thực hiện tuần tự 7 bước:
1. **Bước 1 — Ghe đã cập bến & Đợi Mỏ Neo:** Ghe có `Docked == true` hoặc `Wait > 0` (giảm `Wait` đi `1`) sẽ đứng yên tại chỗ; các ghe còn lại đặt `IsMoving = true`.
2. **Bước 2 — Ý định di chuyển & Kết nối luồng:** Tính $Dest = Pos + Heading$ và cạnh vào $inSide = Heading.\text{Opp}()$. Nếu ngoài biên hoặc gặp `Bank`/`Empty`/`Mother` → `BrokenChannel`. Nếu là `Channel` 2 cạnh phải chứa `inSide`; nếu là `Merge` 3 cạnh phải thuộc 2 nhánh vào (hoặc rẽ theo `SwitchOut` nếu có) → sai thì báo `WrongSide`.
3. **Bước 3 — Kiểm tra Con Nước tại `nextTick`:** Tính `IsHighTide = (nextTick % TidePeriod) < TideHigh`. Nếu vào `Shoal` khi `!nextHighTide` → `RanAground`; nếu vào `Bridge` khi `nextHighTide` → `HitBridge`.
4. **Bước 4 — Kiểm tra Va chạm (`Collision`):** Chặn 3 trường hợp: (a) đâm vào ghe đang đứng yên (`Wait > 0` hoặc `Docked`); (b) 2 ghe cùng chọn 1 ô `Dest`; (c) 2 ghe đi ngược chiều đổi chỗ trực diện (`a.Dest == other.Pos && other.Dest == a.Pos`). *(Đi nối đuôi vào ô ghe trước vừa rời đi trong cùng tick là hợp lệ).*
5. **Bước 5 — Dịch chuyển & Kích hoạt Mỏ Neo:** Cập nhật `Pos = Dest`, `Heading = NextHeading`. Nếu `Pos` có Mỏ Neo → gán `Wait = CoreConstants.AnchorWaitTicks` (`2`).
6. **Bước 6 — Ghép bến & Kiểm tra Đơn hàng (`1 → 2 → 3`):** Duyệt tuần tự `Slots[0..n-1]` từ ô sát `Mother` trở ra kèm cờ `prevAllDocked`: chỉ khi mọi bến trước đã `Docked == true`, ô hiện tại mới kiểm hướng (`occupant.Heading == requiredDir`, sai → `WrongSide`) và số ghe (`occupant.N == requiredOrder`, sai → `WrongOrder`) để đánh dấu `Docked = true`, `Wait = 0`.
7. **Bước 7 — Chụp `Frame` & Kết quả:** Lưu `Frame(nextTick, nextHighTide, boats)`. Nếu mọi ghe đã `Docked` → `Outcome.Won`; nếu vượt `MaxTicks` chưa xong → `FailReason.Timeout` (tại `MaxTicks + 1`).

**Quy tắc phân xử xung đột lỗi (Arbitration Rule):** Lỗi ở bước nhỏ hơn được ưu tiên trước; nếu cùng bước, ưu tiên ghe có `N` nhỏ hơn; thất bại luôn ưu tiên hơn thắng.

### 3.3 Thực thể, Hằng số & Cơ chế chính

- **Hằng số chuẩn (`Assets/_Game/Core/CoreConstants.cs`):**
  - `AnchorWaitTicks = 2`, `DefaultTidePeriod = 4`, `DefaultTideHigh = 2`, `DefaultMaxTicks = 64`, `MaxBoats = 3`.
- **Thực thể chính:**
  - **Ghe con (`Boat`):** `1–3` chiếc đánh số `1, 2, 3` (Đỏ / Vàng / Xanh), gắn cây bẹo nông sản (`watermelon`, `pineapple`).
  - **Ghe Sỉ (`Mother` / ký hiệu `G`):** Đích cuối sông mang biển **"ĐÍCH" / "GOAL"**.
  - **Bến ghép (`DockSlot`):** `1–3` ô thẳng hàng trước `G` (`DockSlotMarker` đổi xanh ngọc khi ghép đúng).
  - **Ngân sách (`Budget`):** Gồm tổng mảnh luồng được phép đặt (`straight + curve`, gộp ngân sách giúp nâng cấp linh hoạt sang Ngã 3) và số **Mỏ Neo (`anchor`)** riêng.
- **Hệ thống hỗ trợ chơi & Kinh tế (`Xu Chợ Nổi`):**
  - **Booster Gợi ý (`HintGhostController`):** Mở tối đa `2` mảnh/neo tiếp theo từ `solution`; **`FREE` ở 3 màn đầu (`w1-01..w1-03`)**, từ màn 4 dùng kho lượt (`5` lượt khởi đầu, `+1` mỗi màn mới mở khóa; hoàn toàn tách biệt với Shop/Daily để bảo toàn tính thuần trí tuệ).
  - **Interactive Step-by-Step Tutorial (`TutorialManager` + `TutorialOverlay` + `DemoPlayer` + `InputGate` + `StepEvaluator`):** Gỡ bỏ hoàn toàn popup chữ & nút Sách cũ; kích hoạt chuỗi hướng dẫn theo tag cơ chế lần đầu gặp (`tutorial_basic`, `multi_boat`, `merge`, `tide`, `anchor`, `fixed_merge`, `asym_tide`), spotlight cắt Shader (`TutorialSpotlight.shader`), nhịp *Xem mẫu (INFO + Tiếp)* rồi *Làm thử (PRACTICE)*, Skip từng chuỗi có xác nhận & lưu tiến độ qua `TutorialProgressStore`.
  - **Thanh Tiến trình Thủy Triều (`TideProgressBarView` + `TideTimelineMath`):** Thanh chia phân đoạn `TideHigh` (xanh ngọc) / Low Tide (cam cát) chạy mượt đồng bộ từng frame `globalTau` trên mọi màn có `HasTideObstacles`.
  - **Kinh tế `Xu Chợ Nổi` (`EconomyService` + `ShopService` + `DailyRewardService`):** Thắng màn lần đầu nhận `+40 / +60 / +80 Xu` theo cụm level, thưởng **Khéo Tay Không Hint (`+15 Xu`)** 1 lần/màn từ `1-4..1-18`, chơi lại nhận `+5 Xu` (giới hạn `5` lần/ngày), kết hợp lịch **Quà Ngày 7 ngày** (`60..250 Xu + Cây Bẹo Hoa Sen` ở Tuần 1, `400 Xu + 1 Bùa` ở Tuần 2+, mốc tích lũy `14`/`30` ngày, tự bảo vệ chuỗi bằng **Bùa Giữ Chuỗi** tối đa `3/3`, và chống tua đồng hồ `ClockTampered`). Tài liệu chi tiết xem tại [`docs/SHOP_DAILY_PLAN.md`](SHOP_DAILY_PLAN.md).

### 3.4 Tiến trình 18 màn Chương 1 (Kiểm chứng 100% qua `LevelSuiteValidationTests`)

Tất cả **18 màn** trong `Assets/_Game/Resources/Levels/w1-01.json` → `w1-18.json` đều đã vượt qua `Validator.ValidateLevel`, `Simulation.Run`, kiểm tra không dư mảnh/chướng ngại, và kiểm tra từng Mỏ Neo đều là **bắt buộc** (bỏ bất kỳ Neo nào sẽ thua):

| Mã | Tên màn (JSON) | Kích thước | Ghe | Chu kỳ Triều | Budget (`S / C / A`) | Chướng ngại cố định & Điểm nhấn thiết kế |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| `w1-01` | Chuyến Hàng Đầu Tiên | `7×6` | `1` | `2/4` | `4 / 0 / 0` | Làm quen nối luồng thẳng; tự bật Sổ tay Tab 1; Bàn tay HD & Hint `FREE` |
| `w1-02` | Khúc Cua Sông Vàm | `8×6` | `1` | `2/4` | `5 / 4 / 0` | Đường lượn chữ S vòng 2 cù lao dừa; Bàn tay HD & Hint `FREE` |
| `w1-03` | Ghe Trước Ghe Sau | `8×6` | `2` | `2/4` | `8 / 1 / 0` | Kéo đâm 2 luồng tạo Ngã 3 nhập làn `1 → 2`; Bàn tay HD & Hint `FREE` |
| `w1-04` | Nhường Đường Kẻo Đụng | `8×6` | `2` | `2/4` | `7 / 4 / 0` | Xuất phát đa hướng (`B1` hướng `S`, `B2` hướng `E` vòng phía Nam) |
| `w1-05` | Ngã Ba Sông Hậu | `9×6` | `3` | `2/4` | `11 / 4 / 0` | Phối hợp **3 ghe** qua nhiều điểm hợp lưu không dùng Neo |
| `w1-06` | Canh Nước Lớn | `8×6` | `1` | `2/4` | `2 / 4 / 0` | **Bãi Nông (`s`)** bắt buộc vòng `+2` ô canh Nước Lớn; tự bật Sổ tay Tab 2 |
| `w1-07` | Nhịp Cầu Đôi | `8×6` | `2` | `2/4` | `5 / 5 / 0` | **Gầm Cầu (`b`)** buộc cả 2 ghe nối đuôi chui chung 1 pha Nước Ròng |
| `w1-08` | Thả Neo Đợi Nước | `8×6` | `1` | `2/4` | `3 / 0 / 1` | **Mỏ Neo đầu tiên**: kẹp luồng thẳng vượt kép `s` + `b`; Sổ tay Tab 3 & Bàn tay HD |
| `w1-09` | Hợp Lưu Nhường Bến | `8×6` | `2` | `2/4` | `6 / 1 / 1` | **Ngã 3 cố định (`┴`)** + 1 Mỏ Neo hãm Ghe 2 nhường Ghe 1 |
| `w1-10` | Ngược Pha Con Nước | `9×6` | `2` | `2/4` | `8 / 3 / 1` | **Bãi Nông dọc (`S`)** + **Gầm Cầu (`b`)** lệch pha + 1 Mỏ Neo |
| `w1-11` | Hai Nhịp Kiên Trì | `9×6` | `2` | `2/4` | `6 / 1 / 2` | Bắt buộc **2 Mỏ Neo** trên 2 nhánh để cùng qua hành lang hẹp `s` + `b` |
| `w1-12` | Sóng Chợ Giữa Dòng | `9×7` | `3` | `2/4` | `9 / 4 / 2` | 3 ghe + `s` + **Cầu dọc (`B`)** + Ngã 3 cố định (`┬`) + 2 Mỏ Neo |
| `w1-13` | Đối Đầu Kênh Hẹp | `9×7` | `2` | `2/4` | `7 / 4 / 1` | Xuất phát đối đầu (`B1` hướng `S`, `B2` hướng `W`), U-turn vòng chui cầu `b` + 1 Neo |
| `w1-14` | Chung Một Mỏ Neo | `10×7` | `3` | `2/4` | `10 / 8 / 1` | **Dùng chung 1 Mỏ Neo** cho cả Ghe 1 & Ghe 3, Ghe 2 luồn vòng trên xen giữa qua `s` |
| `w1-15` | Thủy Triều Lệch Nhịp | `9×7` | `2` | **`2/6`** | `8 / 3 / 2` | **Chu kỳ bất đối xứng `2/6`** (2 Lớn / 4 Ròng) + `2s` + `1b` + 2 Neo |
| `w1-16` | Ba Ngả Cầu Sông | `10×7` | `3` | `2/4` | `9 / 5 / 2` | 3 nhánh hội tụ qua `2b` + `1B` + `1s` + Ngã 3 cố định (`┬`) + 2 Neo |
| `w1-17` | Mê Cung Nghịch Thứ Tự | `10×7` | `3` | `2/4` | `12 / 2 / 2` | Thứ tự vị trí ngược hoàn toàn + **Kênh cong cố định (`┐`, `┘`)** + `s` + `b` + 2 Neo |
| `w1-18` | Bình Minh Cái Răng | `11×7` | `3` | **`3/6`** | `10 / 8 / 3` | **Grand Finale Chương 1**: triều `3/6`, Ngã 3 cố định (`┴`), `2s` + `2b` + `1B` + **3 Neo** |

---

## 4. Thế giới và câu chuyện

- **Bối cảnh:** Lấy cảm hứng từ **Chợ Nổi Miền Tây Nam Bộ** (với màn kết Chương 1 *Bình Minh Cái Răng*), nơi các ghe hàng chở nông sản treo trên cây bẹo tập kết về Ghe Sỉ cuối bến sông phù sa bên cù lao dừa, cầu gỗ và cọc cừ tràm.
- **Nhân vật & Cốt truyện mở rộng:** `[TODO: xác định nhân vật dẫn chuyện / thương lái và cốt truyện nền xuyên suốt các World (Miền Tây, Hội An, Vịnh Hạ Long)]`.

---

## 5. Phong cách nghệ thuật và âm thanh

### 5.1 Phong cách đồ họa & Render Pipeline (URP 14)

- **3D Low-Poly + Toon Outline (`Assets/_Game/Art/Shaders/FloatMarketToon.shader`):**
  - 3 Pass: `ForwardLit` (`UniversalForward`, cel-shading 2 mảng `_ShadowThreshold = 0.45`, `_ShadowSmoothness = 0.02`, nhận cascade shadow), `Outline` (Inverted Hull màu mực `#2D2118`, `_OutlineWidth = 0.012`), và `ShadowCaster`.
  - Kết hợp tô màu phẳng `_BaseColor` với texture từ Tripo (`_UseTexture`) cho 7 model gốc (`Anchor`, `Bank_Palm`, `Boat_Small`, `Bridge`, `Mother_Boat`, `Pole_Pineapple`, `Pole_Watermelon`), **4 model 3D Low-Poly gắn atlas `Tex_ShopProps.png` (`Pole_Lotus`, `Pole_Lantern`, `Pole_Apricot`, `Prop_DragonProw`)** sinh từ `Tools/generate_shop_props.py`, cùng **16 texture UV riêng cho 4 Bộ màu Ghe** sinh từ `Tools/generate_boat_skin_textures.py` *(cho phép thay thế trực tiếp bằng `.prefab` từ Tripo/Blender mà không sửa code)*.
  - `CosmeticThemeApplier` áp đồng bộ **Chủ đề Dòng Sông** (`4` preset shader `ToonWater`), **Bộ màu Ghe** (`4` bộ cache runtime Material với texture `BoatSkins/` giữ tương phản huy hiệu số `1/2/3`), **Cây Bẹo / Mũi Ghe Rồng 3D**, và **Hiệu ứng Sóng & Cập bến** (`GameplayVFX`: Bọt Trắng, Sóng Ngọc Bích, Cánh Hoa Mai, Đom Đóm) cho cả `BoardBuilder3D` lẫn `ShopPreviewStage3D`.
- **Shader Mặt sông & Luồng nước:**
  - `FloatMarketWater.shader` (`"FloatMarket/ToonWater"`): Vẽ dòng chảy `positionWS.xz` trôi **lên phía Bắc (`+Z`, khớp Portrait view)** với 2 tầng nhiễu FBM, chuyển màu mượt Nước Lớn ↔ Nước Ròng theo `_TideLerp` trên nền tốc độ pha `_FlowSpeed` cố định (không trượt/giật pha khi đổi triều).
  - `FloatMarketWaterLane.shader` (`"FloatMarket/WaterLane"`): Áp lên sprite luồng nước bán trong suốt giúp ánh sáng lấp lánh chạy dọc luồng mà giữ nguyên độ sắc nét của phao đỏ & cọc tre.
- **Camera Portrait, Chuyển cảnh & UI (`Portrait`):**
  - **Camera Portrait (`BoardBuilder3D.SetupCamera` + `PortraitCameraController`):** `cameraPitch = 46°`, `cameraYaw = 12°`, tự quét vùng ô chơi được (bỏ bờ `#` thừa) cộng khoảng an toàn `badgeHeadroomWorldY` cho nhãn `ĐÍCH / GOAL` & huy hiệu ghe, giải **Cramer 2×2** để căn tâm đúng vùng viewport giữa Top HUD và Bottom HUD. Hỗ trợ Pinch-Zoom, Scroll Zoom, Pan đa chế độ, Auto-Focus bám ghe lúc chạy, và không giật ngược camera khi chuyển sang màn mây chiến thắng.
  - **Chuyển cảnh mây (`CloudTransition`):** 3 tầng Parallax (`Clouds_Far`, `Clouds_Mid` có tường sương nền 100%, `Clouds_Front`) với hàng chục cụm mây xếp kín toàn màn hình dọc `1080×1920`, `InputBlocker` chặn thao tác trong lúc chuyển cảnh.
  - **UI Portrait, Prefab & SafeArea:** `CanvasScaler` `1080×1920` (`Expand`), `SafeAreaFitter` ưu tiên trục Y cho tai thỏ/gesture bar, `Grid_Levels` lưới `3×6` cho 18 màn trong `MainMenu`, 9-slice `spriteBorder` cho các nút pill (`btn_*`) & khung tre `panel_popup_bamboo`, cùng kiến trúc UI dựng sẵn bằng Prefab + Object Pool (`ShopItemCard.prefab`, `Panel_DailyRewards.prefab`). `[TODO: đóng gói SpriteAtlas cho Art/Sprites/UI/Sliced/; bổ sung ảnh chụp Portrait cho README]`

### 5.2 Hệ thống Âm thanh & Đài Radio nổi

- **Kiến trúc `AudioManager` (`DontDestroyOnLoad`):** Quản lý 4 `AudioSource`: `_bgmA` & `_bgmB` phục vụ crossfade `0.75s`, `_sfxSource` (`ForceToMono` + `Preload`), và **`_tideSfxSource` riêng (`priority = 160`)** chỉ kích hoạt ở màn có `HasTideObstacles` với tự `Stop()` chống chồng tiếng và giảm gain ở tốc độ `2x`.
- **Tài nguyên bản quyền (`CREDITS.md`):** 4 BGM CC BY 4.0 (*Senbazuru*, *Eastern Thought*, *Carefree*, *Bossa Antigua* — Kevin MacLeod) + 11 SFX CC0 1.0 (`Kenney`, `Freesound`, `OpenGameArt`).
- **Đài Radio nổi (`RadioService` + `RadioWheelUI`):** 100% Prefab (`Radio_SystemUI.prefab`, `RadioSlot_Item.prefab`), Fixed Pool 8 ô (4 mặc định, 3 slot cá nhân lưu tại `persistentDataPath/CustomRadio/` + `radio_manifest.json`, 1 nút `+` dùng Windows Win32 picker / Android SAF `FloatMarketAudioPickerFragment.java`).

---

## 6. Công nghệ

| Thành phần | Công nghệ / Thông số thực tế |
| :--- | :--- |
| **Engine & Render** | Unity **`2022.3.62f2`**, Universal Render Pipeline (**`URP 14.0.12`**), `TextMeshPro 3.0.7`, `uGUI 1.0.0`, C# `9.0`, Color Space `Linear` |
| **Định hướng & Build** | Portrait toàn phần: PC cửa sổ kéo giãn `540×960` (`resizableWindow: 1`), Android (`IL2CPP`, `ARMv7 + ARM64`, Min SDK API `22`), Legacy Input Manager (`activeInputHandler: 0`) |
| **Phân tầng Assembly (`.asmdef`)** | 5 Assembly: **`GheGame.Core`** (`noEngineReferences: true`), **`GheGame.Data`**, **`GheGame.Game`**, **`GheGame.Editor`** (`Editor` only), **`GheGame.Tests.EditMode`** (`nunit.framework.dll`) |
| **Kiểm thử tự động** | **`Tools/CoreTests/CoreTests.csproj`** (`net10.0`, NUnit `3.14.0`): **`85` tests** (`3` AsciiGridParser + `8` PathBoardEngine + `24` Simulation/Validator + `2` LevelSuiteValidation + `18` Tutorial/TideTimeline + `30` Economy/Shop/DailyRewards) + script kiểm tra biên dịch Roslyn cho cả 4 assembly Unity |
| **Android Java Plugin** | [`Assets/Plugins/Android/FloatMarketAudioPickerFragment.java`](../Assets/Plugins/Android/FloatMarketAudioPickerFragment.java) — Android Storage Access Framework (`ACTION_OPEN_DOCUMENT`) sao chép file `.mp3`/`.ogg`/`.wav` ≤ `15 MB` trên luồng nền |
| **Công cụ Python trong `Tools/` *(suy đoán từ mã nguồn)*** | • [`Tools/generate_river_sprites.py`](../Tools/generate_river_sprites.py): *(suy đoán)* sinh procedural sprite mặt nước, luồng và một số icon UI bằng `Pillow`.<br>• [`Tools/optimize_models.py`](../Tools/optimize_models.py): *(suy đoán)* chuyển `.glb` sang `.obj`, giảm đa giác và nén texture.<br>• `Tools/generate_shop_props.py`, `generate_boat_skin_textures.py`, `generate_shop_daily_icons.py`, `generate_shop_daily_ui_assets.py`: sinh texture atlas `Tex_ShopProps.png`, 4 `.obj` Shop Props có UV, 16 texture Bộ màu Ghe, 23 icon UI/Shop và Prefab/Scene UI cho Shop & Daily Rewards. |
| **Editor Automation** | `AudioAssetSetupEditor.cs`, `RadioPrefabBuilderEditor.cs`, `PortraitMigrationEditor.cs`, và `ShopSceneBuilderEditor.cs` (bake prefab `.obj` từ `Art/Models/` vào `Resources/Prefabs/Props/`, kiểm tra wiring `ShopItemCard.prefab` / `Panel_DailyRewards.prefab` / `Shop.unity` / `MainMenu.unity`, và đăng ký `EditorBuildSettings`) |

---

## 7. Phạm vi, Tối ưu & Đề xuất Mở rộng (Phase 2+)

### 7.1 Đã hoàn thành tới thời điểm hiện tại
- `GheGame.Core` + `PathBoardEngine` kiểu LinkedIn Zip + **`85/85` test vượt qua `dotnet test`**.
- **18 màn Chương 1 (`w1-01..w1-18`)** cân bằng độ khó tăng tiến, mỗi Neo/chướng ngại đều bắt buộc.
- **Interactive Tutorial System** (`TutorialManager`, `TutorialOverlay`, `DemoPlayer`, `InputGate`, `StepEvaluator`) + **Tide Progress Bar** phân đoạn theo nhịp + **Shop `Shop.unity`** (Scene-authored UI + `ShopItemCard.prefab` Object Pool, Live 3D Stage, 4 Tab, 4 Model 3D có texture, 18 icon riêng, Try-Before-You-Buy) + **Daily Rewards `Panel_DailyRewards.prefab`** ("Chợ Sớm Mỗi Ngày", lịch thực tế Thứ 2 → Chủ Nhật tự lặp hằng tuần, Streak Freeze, khôi phục chuỗi `80 Xu`, mốc `14`/`30` ngày, anti-tamper đồng hồ) + `GameSession.ResetProgress()` reset toàn bộ cả Coins/Shop/Daily.
- Bố cục **Portrait** hoàn chỉnh (`MainMenu`, `Shop`, `Gameplay`), `PortraitCameraController` (Pinch-Zoom + Pan + Auto-Focus), `CloudTransition` 3 tầng mây toàn màn hình, chuyển cảnh thắng liền mạch không giật ngược, mặt nước chảy hướng Bắc (`+Z`).

### 7.2 Tối ưu kỹ thuật đề xuất (Phase 2)
1. **Nén texture Tripo & dựng `SpriteAtlas`:** Gom 36 sprite UI (`Art/Sprites/UI/Sliced/`) vào `SpriteAtlas`, bổ sung `spriteBorder` 9-slice, hạ max texture size/crunch phù hợp cho 3D models để giảm dung lượng APK (~`80.44 MB` ở v0.1.0) và RAM Mobile.
2. **GPU Instancing / Gộp Mesh tĩnh:** Bật GPU Instancing trên material `Bank_Palm` hoặc gộp các khối bờ cát `#` tĩnh mỗi bàn để giảm số Draw Call.
3. **Dọn `Packages/manifest.json` & Inspector Wiring:** Gỡ các package chưa dùng (`com.unity.visualscripting`, `com.unity.timeline`, `modules.terrain`, `modules.vehicles`, `modules.vr`, `modules.xr`) và nối thẳng `runner`/`pathDrawer` cho `PortraitCameraController` thay vì fallback `FindObjectOfType`.
4. **Công cụ & Tiện ích:** Bổ sung công tắc `HapticFeedback.Enabled` lên `Panel_Settings`, dữ liệu hóa trigger `TutorialHandController`/`GameGuideController` sang JSON, và xây dựng **GUI Level Editor** (`EditorWindow`).

### 7.3 Đề xuất Cơ chế Gameplay mới (Phase 2+)
1. **Ngã Ba Chuyển Hướng Xen Kẽ (`Alternating Switch Junction`):** Tận dụng ngay field `Tile.SwitchOut` và nhánh `if (destTile.SwitchOut.HasValue)` đã được cài đặt sẵn trong `CoreTypes.cs` và `Simulation.cs` — mỗi lần ghe đi qua theo chiều ngược hoặc nhánh chia, mũi tên rẽ tự lật giữa 2 nhánh.
2. **Cửa Cống / Cần Gạt Thủy Triều (`Tide Sluice Gate`):** Kích hoạt khi ghe đi qua phao hoặc người chơi chọn trước lượt để đảo pha triều cục bộ.
3. **Dòng Nước Xiết (`Current Boost`):** Đẩy ghe đi `2` ô trong `1 tick` (cặp cơ chế đối xứng với Mỏ Neo dừng `2 tick`).
4. **Trạm Gom Hàng Giữa Sông (`Market Pick-up Buoy`):** Ghe phải đi qua phao thu mua giữa sông trước khi được tính hoàn thành tại Ghe Sỉ.

---

## 8. Rủi ro

| Hạng mục rủi ro | Loại | Mô tả & Tác động |
| :--- | :---: | :--- |
| **Scene chưa sync lại bằng Editor menu sau khi tăng lên 18 màn** | Kỹ thuật / Scene | `MainMenuController.BuildLevelButtonsAutomatically()` đã tự động chỉnh `GridLayoutGroup` `3×6` lúc runtime khi `ids.Length > 12`, nhưng cần chạy lại `PortraitMigrationEditor` trong Unity Editor để lưu cấu hình `3×6` trực tiếp vào `MainMenu.unity` nếu muốn khớp cả lúc Edit Mode. |
| **Dung lượng APK & RAM Mobile** | Hiệu năng | Chưa nén texture 3D hàng loạt và chưa đóng gói `SpriteAtlas` cho UI. |
| **Chưa có GUI Level Editor trực quan** | Công cụ | Thiết kế Chương 2–3 bằng JSON trực tiếp kém trực quan hơn nếu chưa có `EditorWindow` kéo thả. |
| **Kiểm chứng trên thiết bị thật** | QA | `[TODO: test thực tế bản build mới trên thiết bị Android/iOS/PC sau khi chuyển Portrait + mở rộng 18 màn]` |

---

## 9. Quyết định thiết kế

1. **Tách `GheGame.Core` thuần C# (`noEngineReferences: true`) & giữ nguyên lưới dữ liệu khi chuyển Portrait:** Chỉ xoay `90° CCW` tại tầng View (`GridCoords.Rotate90CCW = true`), giúp toàn bộ `Simulation`, `Validator`, `PathBoardEngine` và `18` file JSON hoàn toàn giữ nguyên hệ tọa độ chuẩn, dễ kiểm thử bằng `dotnet test` (~`0.3s` cho cả `37` test).
2. **Cân bằng Portrait bằng Cramer `2×2` & Giữ `IsDeparting` qua pha chuyển mây:** Thay vì đặt tâm Camera theo tâm hình học toàn màn, `BoardBuilder3D.SetupCamera` giải hệ Cramer `2×2` đưa tâm bảng chơi vào đúng giữa `TopHudBar` và `BottomHudBar`; đồng thời `GameplayRunner` bỏ khoảng chờ `WaitQuarterSecond` và giữ `IsDeparting = true` tới khi `CloudTransition` phủ kín màn hình để camera không bao giờ giật lùi lúc ghe rời bến.
3. **Mỏ Neo làm ẩn số/hủy trừu tượng qua Countdown & Bắt buộc về logic:** Tất cả `18` màn mới được thiết kế với quy tắc kiểm chứng kép: mọi mảnh đặt trong `solution`, mọi `Shoal`/`Bridge`, và **mọi `Anchor`** đều là điều kiện cần (xóa bất kỳ Mỏ Neo nào mô phỏng sẽ thất bại).
4. **Chuẩn hóa toàn bộ Code Comments & XML Docs sang Tiếng Anh:** Phục vụ cộng tác quốc tế và mở rộng đội ngũ kỹ thuật dễ đọc mã nguồn C#/Shader, trong khi giữ nguyên văn bản hiển thị tiếng Việt của người chơi trong `LocalizationUtils.ViTable` và tên màn JSON.
