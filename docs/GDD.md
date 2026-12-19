# Game Design Document (GDD) — Float Market

> **Phiên bản:** `v0.3.0` · **Cập nhật:** `2026-12-19`  
> **Nguồn sự thật:** Đồng bộ trực tiếp từ mã nguồn (`GheGame.Core`, `GheGame.Data`, `GheGame.Game`, `GheGame.Editor`) và `ChapterConfig`.

---

## 1. Tổng quan

- **Tên game:** Float Market *(Chợ Nổi Miền Tây)*
- **Thể loại:** 3D tick-based deterministic grid puzzle (giải đố nối luồng sông theo nhịp rời rạc, Zero RNG)
- **Nền tảng:** Android (chính, Portrait `1080×1920`, IL2CPP, Min SDK 22, DX11 trong Unity Editor `2022.3.62f2`) và PC Standalone (`540×960` cửa sổ kéo giãn để kiểm thử dọc)
- **Mô tả một câu:** Dẫn `1–3` ghe chở nông sản qua lưới kênh rạch miền Tây và rừng dừa, tận dụng bèo, dòng xiết, chuông–cổng và cống chui để cập bến Ghe Sỉ theo đúng thứ tự `1 → 2 → 3`.

---

## 2. Vòng lặp chơi

1. **Chọn chương & màn (`MainMenu.unity`):** Thanh chọn tab **Chương 1: Chợ Nổi** (`18` màn) và **Chương 2: Rừng Dừa** (`12` màn). Màn đã qua mở khóa màn tiếp theo và lưu qua `PlayerPrefs` (`GameSession`).
2. **Vẽ đường (`Gameplay.unity`):** Người chơi chạm/kéo nối luồng trên ô nước trống (`.`), kéo ngược để rút mượt kiểu *LinkedIn Zip*, tạo ngã ba trên màn nhiều ghe, hoặc chuyển sang công cụ **Mỏ Neo** để đặt Neo lên đoạn thẳng. Hỗ trợ Undo/Redo, Reset, Hint Booster (`FREE` ở 3 màn đầu `w1-01..w1-03`), và Camera Portrait (pinch/scroll zoom, pan, auto-focus).
3. **Chạy mô phỏng tất định (`Simulation.Run`):** Khi bấm Play (hoặc `Space`), lõi `GheGame.Core` mô phỏng toàn bộ ván chơi theo từng tick và phát lại mượt 3D (hỗ trợ tua nhanh `2x`).
4. **Kết quả màn:**
   - **Thắng:** Lưu tiến độ, cộng `Xu Chợ Nổi` (có thưởng Khéo Tay khi không dùng Hint), Ghe Sỉ kéo đoàn rời bến hướng Bắc (`+Z`) qua chuyển cảnh mây 3 tầng (`CloudTransition`).
   - **Thua:** Rung camera nhẹ, vòng sóng đỏ, icon cảnh báo 3D tại ô lỗi (`BrokenChannel`, `WrongSide`, `AgainstCurrent`, `HitClosedGate`, `Collision`, `WrongOrder`, `Timeout`) và Toast giải thích; giữ nguyên luồng để sửa ngay.
5. **Popup hoàn thành chương (`VictoryPopupController`):** Chỉ xuất hiện khi hoàn thành màn cuối của một chương (`GameSession.IsLastLevelOfCurrentChapter`):
   - Có **2 nút**: **Tiếp theo** (vào màn đầu tiên của chương kế tiếp) và **Về Menu**.
   - Ở chương cuối cùng (`w2-12`), nút **Tiếp theo** tự động ẩn (`GameSession.TryGetNextChapterFirstIndex == false`).
6. **Hệ thống phụ trợ:** `Shop.unity` (4 tab trang trí 3D/Shader/VFX + Bùa Giữ Chuỗi, **không bán Hint**) và popup Quà Ngày 7 ngày (`DailyRewardPopupUI`), cùng Đài Radio nổi 8 kênh (`Radio_SystemUI.prefab`).

---

## 3. Bố cục màn

- **Đất liền chỉ là viền trang trí:** Ký tự `#` (`TileKind.Bank`) chỉ nằm ở viền ngoài của lưới; vùng chơi chính bên trong là lưới ô đều mở (`TileKind.Empty` `.`), tham khảo bố cục *Railbound*.
- **Hướng hiển thị Portrait:** Lưới dữ liệu chuẩn đặt Ghe Sỉ (`G`) ở biên phải `x = Width - 1`, mọi bến `slots` yêu cầu hướng vào `E`. Tầng hiển thị xoay `90° CCW` (`GridCoords.Rotate90CCW = true`) để dòng sông và Ghe Sỉ hướng lên phía Bắc (`+Z`).
- **Mảnh cố định là ràng buộc:** Các ô `|`, `-` nội lưới không xếp thành chuỗi liền dẫn đường sẵn mà đóng vai trò điểm bắt buộc đi qua để tạo quyết định rẽ.

---

## 4. Cơ chế

Toàn bộ luật đọc trực tiếp từ `Assets/_Game/Core/Simulation.cs`, `CoreTypes.cs`, `CoreConstants.cs` (`AnchorWaitTicks = 2`, `HyacinthSlowTicks = 1`, `CurrentMaxExtraSteps = 1`, `MaxGateChannels = 2`, `MaxBoats = 3`, `DefaultMaxTicks = 64`).

| Cơ chế | Ký hiệu / Loại | Luật chơi (từ `Simulation.cs`) | Tác dụng với đường thuyền | Giới thiệu lần đầu |
| :--- | :---: | :--- | :--- | :---: |
| **Mảnh cố định** | `\|` `-` `┌` `┐` `└` `┘` (`Channel`) | Đường cố định 2 cạnh; phải đi vào đúng cạnh mở, sai → `WrongSide`. | Ràng buộc hướng và buộc rẽ vòng khỏi đường thẳng tham lam. | Ch.1 — `w1-01` (`\|`), `w1-02` (`\|` + `-`) |
| **Mảnh Merge tự tạo** | 3 cạnh + `MergeOut` (`Merge`) | Có trục thẳng chứa `MergeOut.Opp()`; vào từ nhánh thường thoát `MergeOut`; đi ngược `MergeOut` → `WrongSide` (nếu không có `SwitchOut`). | Gộp 2–3 ghe dùng chung luồng hẹp về bến. | Ch.1 — `w1-03` (`merge`), `w1-05` (`multi_boat`) |
| **Bèo Lục Bình** | `h` / `H` (`Hyacinth`) | Đường thẳng 2 chiều; ghe đầu dọn bèo và bị `Wait = 1` (`HyacinthSlowTicks = 1`), các ghe sau đi qua không trễ (`Wait = 0`). | Trễ nhịp đúng 1 tick cho ghe đầu, mở thoáng vĩnh viễn cho ghe sau. | Ch.1 — `w1-06` (`hyacinth`) |
| **Mỏ Neo** | Đặt trên kênh thẳng (`Anchor`) | Không đặt lên ô xuất phát/slot bến; mỗi lần ghe vào đều bị `Wait = 2` (`AnchorWaitTicks = 2`). | Tạo độ trễ chủ động để đảo thứ tự cập bến `1 → 2 → 3`. | Ch.1 — `w1-08` (`anchor`) |
| **Merge cố định** | `├` `┤` `┬` `┴` (`Merge`) | Ngã 3 chốt sẵn hướng ra `MergeOut` trong dữ liệu level. | Điểm cổ chai ép mọi nhánh hội tụ đúng chiều. | Ch.1 — `w1-09` (`fixed_merge`) |
| **Dòng Chảy Xiết / Hồi Lưu** | `>` `<` `^` `v` (`Current`) | Phải vào từ `opp(FlowDir)`, sai → `AgainstCurrent`. Sau sub-step A, ghe được đẩy thêm `+1` ô ở sub-step B (tối đa `2` ô/tick). | Tăng tốc vượt mặt ghe khác hoặc cưỡi dòng hồi lưu `<` hướng Tây để đảo nhịp. | Ch.1 — `w1-10` (`current`), `w1-11` (`<`) |
| **Phao Chuông & Cổng** | `p`/`P` (`Bell`), `d`/`D` (`Gate`) | 2 kênh màu (`0`: Cam, `1`: Tím). Đầu mỗi sub-step chụp `gateSnap`; qua `Gate` cần `gateSnap[ch] == true` (sai → `HitClosedGate`). Chạm `Bell` đảo trạng thái `gateOpen[ch]` cuối sub-step. | Mở/đóng cổng từ xa theo đúng nhịp thời gian giữa các ghe. | Ch.2 — `w2-01` (`gate_bell`) |
| **Cống Chui** | `O` (`Culvert`, ghép cặp `pairId` `0`/`1`) | Vào từ `OpenSide` → ẩn `InTunnel = true` 1 tick → trồi ra ở cửa đối diện hướng `partner.OpenSide`. Hai ghe ngược chiều trong cùng cặp va chạm. | Đi tắt ngầm xuyên qua vùng lưới và đổi hướng xuất phát. | Ch.2 — `w2-05` (`culvert`) |

---

## 5. Thuyền và cống

- **Cổng hai cánh vòm đá (`Gate.prefab` & `BoardMechanicsVisuals.cs`):** Gồm 3 mesh kín nước (`Gate_Posts`, `Gate_LeafLeft`, `Gate_LeafRight`). Khi đóng, hai cánh khép khít ở giữa (`x = 0`). Khi mở, hai cánh tách đối xứng từ đường giữa và mở về phía trước theo hướng thuyền (`+Z`) bằng tween mượt `gateTweenDuration = 0.70s` (`LeafLeftPivot` quay `Ry(-swingAngle)`, `LeafRightPivot` quay `Ry(+swingAngle)`).
- **Cống chui (`Culvert.prefab`):** Khi ghe đi vào cửa `OpenSide`, mô phỏng đánh dấu `InTunnel = true` trong 1 tick rồi xuất hiện lại ở cửa ghép cặp đúng `partner.OpenSide`. Thân thuyền nằm gọn dưới vòm cống, không lộ xuyên mái.
- **Badge số hiệu (`BoatNumberBadge.cs`):** Bám theo thuyền trong suốt quá trình di chuyển, gọi `SetVisible(false)` ẩn ngay khi thuyền chui vào trong cống và hiện lại đúng lúc thuyền trồi ra cửa bên kia.

---

## 6. Chương và màn

Số liệu đồng bộ từ `ChapterConfig` mặc định (`ChapterDefaultsFactory`) và bộ 30 file JSON đang chạy trong `Assets/_Game/Resources/Levels/`:

| Chương | Mã màn | Số màn | Kích thước lưới | Cơ chế mới theo chương | Đường cong độ khó |
| :--- | :---: | :---: | :---: | :--- | :--- |
| **Ch.1: Chợ Nổi** | `w1-01..w1-18` | `18` | `9×7` → `12×8` | Mảnh cố định (`w1-01`), `merge` (`w1-03`), 3 ghe (`w1-05`), `hyacinth` (`w1-06`), `anchor` (`w1-08`), `fixed_merge` (`w1-09`), `current` (`w1-10`), hồi lưu `<` (`w1-11`) | 1 ghe cơ bản (`len 7–8`) → 2–3 ghe phối hợp (`len 6–11`, tăng `states` lên `7232` ở `w1-18`). |
| **Ch.2: Rừng Dừa** | `w2-01..w2-12` | `12` | `10×7` → `13×8` | `bell` & `gate` (`w2-01`), `culvert` (`w2-05`), tổng hợp cả 6 cơ chế (`w2-12`) | 2–3 ghe Chuông/Cổng → hạ nhịp nhẹ ở `w2-05` (1 ghe giới thiệu Cống) → tăng dốc tới chung kết `w2-12` (`len 14`, `states 14037`). |

---

## 7. Hệ thống level

- **Sinh level bằng Editor:** Thực hiện trong **Float Market Tool** (`Float Market → Float Market Tool`, nhóm **Level**), cấu hình lưu trong `ChapterConfig` (`Chapter1_Config.asset`, `Chapter2_Config.asset`), dùng seed gốc suy ra seed riêng từng màn để tái tạo 100%.
- **Lưu an toàn:** Chỉ ghi các màn đạt tiêu chí vào `Assets/_Game/Resources/Levels/`; có hộp thoại xác nhận trước khi ghi đè và tự sao lưu file cũ vào `Backups/Levels_<timestamp>/`.
- **Tóm tắt tiêu chí validate (ngưỡng mặc định trong `ChapterConfig`):**
  - Giải được bằng A\* trong ngân sách; `0` ô `#` nội lưới; cơ chế cách ghe `dist >= 2`.
  - Độ dài ngắn nhất đạt ngưỡng màn (`>= 5` cho màn đầu, `>= 6–8` về sau).
  - Tỉ lệ ô tự vẽ `>= 60%` (không tính ô xuất phát & bến).
  - **Greedy baseline thất bại** (cả `greedy_straight`, `greedy_hv`, `greedy_vh`).
  - **Không mảnh thừa & cơ chế intro bắt buộc** (Ablation test).
  - Số lời giải đếm được `<= 10`; `statesExplored` đạt ngưỡng màn (`>= 10` → `>= 80`).
  - Không vượt quá `validationTimeoutMs = 2000ms`; điểm độ khó nằm trong khoảng `[minDifficulty, maxDifficulty]` và tăng so với màn trước (có `allowedDropFromPrev`).
- **Chi tiết toàn bộ thuật toán & công thức:** xem [`docs/LevelGeneration.md`](LevelGeneration.md).

---

## 8. Công cụ nội bộ

Mọi công cụ Unity Editor đã được hợp nhất về **một mục menu duy nhất**: **`Float Market → Float Market Tool`** (`FloatMarketToolWindow.cs`), điều hướng một cấp bên trái gồm 6 nhóm:
- **Level (chính):** Chọn `ChapterConfig`, chỉnh seed/tham số/ngưỡng, **Generate chương**, **Nạp JSON & Validate**, **Hủy**, **Sinh lại / Validate** từng màn, **preview lưới** kèm overlay lời giải, **Lưu màn Đạt** có xác nhận và backup.
- **Mechanics:** Bake prefab 3D cơ chế (`Hyacinth`, `Bell`, `Gate` 2 cánh, `Culvert`), material, sprite cảnh báo và sync `AudioLibrary`.
- **Shop:** Bake prefab 3D phụ kiện shop, kiểm tra wiring prefab/scene và Build Settings.
- **Portrait:** Đồng bộ bố cục dọc cho scene/prefab và build Windows PC / Android APK.
- **UI:** Tạo/gắn prefab Đài Radio (`RadioSlot_Item`, `Radio_SystemUI`).
- **Audio:** Đồng bộ `AudioLibrary.asset` và reimport audio tối ưu cho Android.

Hướng dẫn dùng và thuật toán level xem tại [`docs/LevelGeneration.md`](LevelGeneration.md).

---

## 9. Chưa quyết định

- Số chương cuối cùng và nội dung mở rộng sau Chương 2 (*Chợ Nổi* & *Rừng Dừa*).
- Nhân vật dẫn chuyện / cốt truyện nền xuyên suốt các chương.
- Cơ chế tiếp theo sau v0.3 (`SwitchOut` ngã ba chuyển hướng, trạm gom hàng giữa sông, chấm 1–3 sao theo Par Budget).
- Giấy phép mã nguồn (MIT / Apache 2.0 / Proprietary) và tích hợp IAP / Rewarded Ads (`IPurchaseGateway`).
- Kiểm thử build thực tế trên thiết bị iOS và tối ưu sâu APK (`SpriteAtlas`, nén texture hàng loạt, dọn package thừa).

---

## 10. Lịch sử thay đổi

| Phiên bản | Ngày | Tóm tắt thay đổi chính |
| :--- | :---: | :--- |
| `v0.1.0–v0.2.0` | `2026-12-11..14` | Khởi tạo lõi `GheGame.Core`, đồ họa Toon URP 14, chuyển bố cục Portrait (`1080×1920`), Đài Radio 8 kênh, Interactive Tutorial, Shop & Daily Rewards. |
| `v0.3.0` | `2026-12-18..19` | Gỡ bỏ hoàn toàn hệ thống Thủy triều (`Shoal`/`Bridge`), thêm `Hyacinth`, `Current` / hồi lưu `<`, `Bell & Gate` (cổng đá 2 cánh mở đối xứng về trước) và `Culvert` qua 30 màn lưới mở kiểu Railbound (18 Ch.1 + 12 Ch.2); thêm popup hoàn thành chương; hợp nhất 11 menu Editor cũ về **Float Market Tool** (xóa hook screenshot cũ); xây dựng engine sinh/validate level C# thuần (SAW, SA, A\*, Branch & Bound, Greedy, Ablation, Điểm độ khó) + `ChapterConfig` + `docs/LevelGeneration.md`; dọn 5 file tài liệu lỗi thời và đồng bộ lại `docs/GDD.md`. |
