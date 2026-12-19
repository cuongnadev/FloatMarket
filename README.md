# Float Market

**Float Market** *(Chợ Nổi Miền Tây)* là tựa game puzzle 3D nối luồng sông nước theo nhịp rời rạc (*tick-based deterministic grid*), thiết kế tối ưu cho màn hình dọc (**Portrait `1080×1920`**) với phong cách 3D Low-Poly + Toon Outline (`#2D2118`). Người chơi đặt luồng nước và Mỏ Neo trong giới hạn ngân sách (`Budget`) để dẫn `1–3` ghe chở nông sản cập đúng bến ghép vào Ghe Sỉ (`Mother`) theo thứ tự đơn hàng `1 → 2 → 3` vượt qua Bèo Lục Bình, Dòng Chảy Xiết / Hồi Lưu, Phao Chuông & Cổng 2 cánh, và Cống Chui.

---

## Ảnh gameplay

![Gameplay Float Market — Màn 1 (w1-01)](docs/images/gameplay.gif)

### Ảnh chụp & Khoảnh khắc nổi bật

| Màn hình chính (`MainMenu`) | Chọn màn Chương 1 & 2 (`1-1` → `2-12`) |
| :---: | :---: |
| ![Màn hình chính Float Market](docs/images/main-menu.png) | ![Chọn màn Chương 1](docs/images/level-select.png) |
| **Màn 1 (`w1-01`) — Nối luồng sông** | **Trạng thái thắng màn (`Delivery Complete`)** |
| ![Màn 1 w1-01](docs/images/gameplay-level1.png) | ![Trạng thái thắng màn Float Market](docs/images/win-state.gif) |

---

## Trạng thái hiện tại

**Phiên bản:** `v0.3.0` — Mechanics Overhaul & Open-Grid Puzzle (**6 cơ chế: Mỏ Neo, Ngã 3 cố định, Bèo Lục Bình `Hyacinth`, Dòng Chảy Xiết / Hồi Lưu `Current`, Phao Chuông & Cổng 2 cánh `Bell & Gate`, Cống Chui Rừng Dừa `Culvert`** — **30 màn** lưới mở qua Chương 1 & Chương 2)

- [x] **Lõi mô phỏng tất định (`GheGame.Core`):** Hỗ trợ `1–3` ghe, luồng thẳng/cong, Ngã 3 (`Merge`), **Dòng Chảy Xiết (`Current`: `> < ^ v`)** với mô phỏng 2 Sub-step (`Sub-step A` đi thường + `Sub-step B` đẩy `+1` ô, giới hạn cứng `2` ô/tick), **Bèo Lục Bình (`Hyacinth`: `h H`)** làm chậm `1` tick rồi dạt rộng biến mất mở đường cho ghe sau, **Phao Chuông & Dây Chắn (`Bell & Gate`: `p P`, `d D`)** 2 kênh màu (Cam Tròn / Tím Thoi), **Cống Chui Rừng Dừa (`Culvert`: `O`)** 2 cặp cửa (Xanh Ngọc Tròn / Hồng Sen Sao) đi ngầm `1` tick, Mỏ Neo (`Anchor`, đợi `2` tick), và ghép bến tuần tự `1 → 2 → 3`.
- [x] **117 Unit Tests (`Tools/CoreTests` & EditMode):** `AsciiGridParserTests` + `PathBoardEditorTests` (vẽ/rút mượt LinkedIn Zip + chống tạo ngã ba giả cạnh `<`/`-`) + `SimulationTests` (gồm unit test đầy đủ cho `Hyacinth`/`Current`/`Bell`/`Gate`/`Culvert`/2-Sub-step & `Validator`) + `LevelSuiteValidationTests` (kiểm định toàn bộ **30 màn**, độ cần thiết của mảnh/neo/bèo/dòng xiết/dòng hồi lưu/chuông/cổng/cống & interactive drag) + `LevelGenPipelineTests` (kiểm định 7 thuật toán sinh/validate level thuần C#) + `TutorialSystemTests` (9 chuỗi hướng dẫn & song ngữ VI `<= 12` từ) + `EconomyShopTests`.
- [x] **30 màn qua 2 Chương (`w1-01..w1-18` & `w2-01..w2-12`):** Chương 1 *Chợ Nổi* (18 màn — gồm `w1-11` & `w1-15` cưỡi dòng hồi lưu `<`) và Chương 2 *Rừng Dừa* (12 màn — Chuông & Cổng, Cống Chui, và chung kết `w2-12`). `MainMenuController` tự dựng thanh chọn tab 2 Chương. Lưu tiến độ mở khóa, sao hoàn thành & Booster qua `PlayerPrefs`.
- [x] **Thế giới 3D Portrait & Custom URP 14 Shaders:** Xoay hiển thị `90° CCW` (`GridCoords.Rotate90CCW`) hướng cửa thoát ra Bắc (`+Z`), mặt sông `FloatMarketWater.shader` chảy xuôi Bắc, `FloatMarketCurrent.shader` (`_ScrollSpeed=2.4`), `FloatMarketToon.shader`, `FloatMarketWaterLane.shader`, `PortraitCameraController`, `CloudTransition`.
- [x] **Trải nghiệm chơi & Hỗ trợ:** Vẽ luồng & rút ngược mượt kiểu LinkedIn Zip (`PathBoardEngine` + `PathDrawerInput`) né bờ cát qua BFS, Undo/Redo theo nét, Tua nhanh `2x`, Booster Gợi ý (`HintGhostController`), Sổ tay Luật chơi 3 Tab (`GameGuideController`), Bàn tay hướng dẫn (`TutorialHandController`), rung Haptic Android (`HapticFeedback`) và `SafeAreaFitter`.
- [x] **Âm thanh bản quyền & Đài Radio nổi 8 kênh:** 4 BGM (`CC BY 4.0`) + 15 SFX (`CC0 1.0` & procedural `sfx_current`, `sfx_hyacinth`, `sfx_bell`, `sfx_gate`, `sfx_culvert`) nạp qua `AudioLibrary`, và bánh xe Radio `100% Prefab + Fixed Pool` hỗ trợ thêm tối đa 3 file nhạc từ máy qua Windows Explorer / Android SAF (`FloatMarketAudioPickerFragment.java`).
- [x] **Đa ngôn ngữ Việt / Anh:** Đồng bộ trọn vẹn khóa dịch (`LocalizationKeys` / `LocalizationUtils`), toàn bộ comment/summary mã nguồn đã chuẩn hóa sang tiếng Anh.

---

## Yêu cầu

- **Unity Editor:** `2022.3.62f2` *(xem `ProjectSettings/ProjectVersion.txt`)*
- **Packages chính (`Packages/manifest.json`):**
  - `com.unity.render-pipelines.universal`: `14.0.12`
  - `com.unity.textmeshpro`: `3.0.7`
  - `com.unity.ugui`: `1.0.0`
  - `com.unity.test-framework`: `1.1.33`
- **.NET SDK** *(tùy chọn, dùng khi chạy nhanh 117 unit test lõi & kiểm định 30 level từ terminal qua `dotnet test Tools/CoreTests/CoreTests.csproj --no-restore`)*

---

## Cài đặt và chạy

1. Clone repository về máy:
   ```bash
   git clone https://github.com/cuongnadev/FloatMarket.git
   ```
2. Mở **Unity Hub**, chọn **Add → Add project from disk** và trỏ tới thư mục vừa clone; mở bằng phiên bản **Unity `2022.3.62f2`**.
3. Trong Unity Editor, mở scene khởi chạy chính **`Assets/Scenes/Boot.unity`** để chạy trọn vẹn luồng `Boot → MainMenu → Gameplay` *(hoặc mở trực tiếp `Assets/Scenes/MainMenu.unity` / `Assets/Scenes/Gameplay.unity` khi test nhanh; màn hình mặc định là Portrait `540×960` cửa sổ kéo giãn trên PC và khóa dọc trên Mobile)*.
4. *(Tùy chọn)* Chạy nhanh bộ Unit Test lõi & kiểm định 30 màn ngoài Unity từ thư mục gốc repo:
   ```bash
   dotnet test Tools/CoreTests/CoreTests.csproj
   ```

---

## Điều khiển

*(Tổng hợp trực tiếp từ `PathDrawerInput.cs`, `PortraitCameraController.cs`, `GameplayRunner.cs`, `GameGuideController.cs`, `RadioWheelUI.cs` và `RadioSlotItemView.cs` — dự án dùng Unity Legacy Input Manager `activeInputHandler: 0`)*

| Thao tác / Phím | Ngữ cảnh | Chức năng |
| :--- | :--- | :--- |
| **Chuột trái / Chạm & kéo** | Edit Mode (trên mặt nước) | Đặt luồng nước (BFS né bờ cát & cầu quay ngang), kéo ngược dọc đường đã vẽ để rút mượt liên tiếp, chạm mảnh sẵn có để xóa nhanh hoặc xoay nhánh `MergeOut`, hoặc đặt/nhấc Mỏ Neo khi bật chế độ Neo |
| **Chuột phải** | Edit Mode (PC) | Xóa nhanh mảnh luồng hoặc nhấc Mỏ Neo tại ô con trỏ |
| **Pinch 2 ngón / Cuộn chuột** | Mọi lúc trong Gameplay | Phóng to / thu nhỏ bàn chơi hướng về điểm chạm / trỏ chuột |
| **Kéo 2 ngón / Kéo từ vùng cát ngoài sông / Nút Kéo Cam / `Alt + Kéo trái` / Chuột giữa / `WASD` hoặc Mũi tên** | Khi đã Zoom gần hoặc đang chạy mô phỏng | Di chuyển vùng quan sát Camera mượt quanh bàn chơi; bấm nút **Reset Camera** để thu gọn về khung toàn bàn |
| **`Space`** | Gameplay | Chạy mô phỏng (`Play`) hoặc Dừng về chế độ chỉnh sửa (`Stop`) |
| **`F`** | Đang chạy mô phỏng | Bật / tắt chế độ Tua nhanh `2x` |
| **`Z`** | Edit Mode | Hoàn tác (`Undo`) trọn nét vẽ gần nhất |
| **`Y`** | Edit Mode | Làm lại (`Redo`) nét vẽ vừa hoàn tác |
| **`R`** | Edit Mode | Xóa toàn bộ luồng & Mỏ Neo người chơi đã đặt trong màn hiện tại (`Reset`) |
| **`Esc`** | Khi mở Popup / Radio | Đóng Sổ tay hướng dẫn (`GameGuideController`) hoặc đóng modal / bánh xe Radio |
| **Chạm đĩa nhạc / Ô Radio** | MainMenu & Gameplay | Mở bánh xe Radio; chạm ô để đổi bài với crossfade `0.75s`; chạm `+` thêm nhạc (`.mp3`/`.ogg`/`.wav`, ≤ `15 MB`) |
| **Nhấn giữ `0.45s` / Chuột phải vào ô** | Bánh xe Radio | Mở hộp thoại quản lý ô (Đổi tên / Thay file / Xóa bài tự chọn / Ẩn bài mặc định) |

---

## Cấu trúc thư mục

```text
Float Market/
├─ Assets/
│  ├─ _Game/                # Toàn bộ code, shader, art, prefab, levels và test của game
│  │  ├─ Core/              # Lõi mô phỏng & PathBoardEngine thuần C# (GheGame.Core, noEngineReferences: true)
│  │  ├─ Data/              # DTO & nạp JSON màn chơi (GheGame.Data)
│  │  ├─ Game/              # View, Audio, Board 3D Portrait, Camera, Gameplay, Localization, UI (GheGame.Game)
│  │  ├─ Editor/            # FloatMarketToolWindow, LevelGen/ (ChapterConfig & solver/generator thuần C#), Mechanics/Audio/Shop/Portrait/Radio tools (GheGame.Editor)
│  │  ├─ Tests/EditMode/    # Bộ NUnit EditMode tests (GheGame.Tests.EditMode)
│  │  ├─ Art/               # Models 3D, Materials, Fonts, Portrait Sprites/UI và 3 Shaders URP 14
│  │  ├─ Prefabs/           # Radio Prefabs (Radio_SystemUI, RadioSlot_Item)
│  │  └─ Resources/         # Levels (w1-01..18.json, w2-01..12.json), AudioLibrary.asset, Prefabs & Sprites động
│  ├─ Audio/                # 4 file nhạc nền (Music/) và 15 hiệu ứng âm thanh (SFX/)
│  ├─ Plugins/Android/      # Java Android SAF Plugin (FloatMarketAudioPickerFragment.java)
│  ├─ Scenes/               # 4 scene chính: Boot.unity, MainMenu.unity, Shop.unity, Gameplay.unity (Portrait)
│  ├─ Settings/             # Cấu hình URP Asset & Renderer
│  └─ TextMesh Pro/         # Tài nguyên và shader mặc định của TextMeshPro
├─ Packages/                # manifest.json & packages-lock.json (Unity 2022.3.62f2, URP 14.0.12)
├─ ProjectSettings/         # Thiết lập Portrait (540x960 / Android), Build Settings, Graphics Settings, Tags/Layers
├─ Tools/                   # CoreTests.csproj & script Python (boat_gen, mechanics_gen, level_gen)
└─ docs/                    # Tài liệu thiết kế (docs/GDD.md, docs/LevelGeneration.md, docs/images/)
```

---

## Roadmap

- **Phase 1 (`v0.1.0–v0.2.0` — Đã hoàn thành):** Lõi mô phỏng tất định + vẽ đường mượt LinkedIn Zip, đồ họa 3D Low-Poly Toon + URP shaders, bố cục Portrait + Camera Cramer `2×2` + `CloudTransition`, Interactive Tutorial, Shop `Shop.unity` & Daily Rewards, Đài Radio nổi 8 kênh đa nền tảng.
- **Mechanics Overhaul & Level Tool (`v0.3.0` — Hiện tại):**
  - Gỡ bỏ hoàn toàn hệ thống Thủy triều cũ (`Shoal`/`Bridge`); hoàn thiện 6 cơ chế gồm bãi bèo `Hyacinth.obj` dạt rộng hai bên rồi chìm & thu nhỏ biến mất, sửa lỗi vẽ cua cạnh `<`/`-` tạo ngã ba giả trong `PathBoardEngine`, làm bật hiệu ứng lao vút `Current` & dòng hồi lưu `<`.
  - Triển khai đầy đủ 30 màn lưới mở kiểu Railbound qua 2 Chương (`w1-01..w1-18` & `w2-01..w2-12`): **Phao Chuông & Cổng đá 2 cánh (`Bell & Gate`: `p P`, `d D`)**, **Cống Chui Rừng Dừa (`Culvert`: `O`)**, popup hoàn thành chương, thanh chọn tab 2 Chương trong `MainMenuController`, 9 chuỗi Tutorial, 15 SFX và **`117/117`** Unit Tests pass.
  - Hợp nhất toàn bộ công cụ Unity Editor về một cửa sổ duy nhất **`Float Market -> Float Market Tool`** tích hợp engine sinh/kiểm định level thuần C# (`ChapterConfig`, SAW, SA, A\*, Branch & Bound, Greedy, Ablation, Điểm độ khó) và tài liệu `docs/LevelGeneration.md`.
- **Lộ trình tiếp theo (`v0.4.0`+ — xem `docs/GDD.md`):**
  - Ngã 3 chuyển hướng xen kẽ (`SwitchOut`) và Trạm gom hàng giữa sông.
  - Bổ sung World 2 (*Phố cổ Hội An*), World 3 (*Vịnh Hạ Long*), chấm **1–3 Sao theo Par Budget**, **GUI Level Editor**, dữ liệu hóa Tutorial/Localization, công tắc Haptic trên UI và tối ưu APK (`SpriteAtlas`, nén texture Tripo, GPU Instancing `Bank_Palm`, dọn package thừa trong `manifest.json`).

---

## Đóng góp

- **Quy ước commit:** Sử dụng tiền tố rõ ràng theo loại thay đổi (`feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`), mô tả ngắn gọn phạm vi sửa.
- **Quy ước branch:** Nhánh chính `master`; các tính năng hoặc bản sửa mới nên tách từ `master` theo mẫu `feat/<mo-ta>`, `fix/<mo-ta>`, `docs/<mo-ta>`.
- **Kiểm tra trước khi commit:** Nếu có chỉnh sửa logic hoặc level trong `Assets/_Game/Core/` hay `Assets/_Game/Resources/Levels/`, bắt buộc chạy `dotnet test Tools/CoreTests/CoreTests.csproj --no-restore` đảm bảo **`117/117` test pass** và giữ `GheGame.Core` không tham chiếu `UnityEngine`/`UnityEditor`.

---

## Tài liệu

- [Game Design Document (GDD)](docs/GDD.md)
- [Thuật toán sinh & kiểm định level](docs/LevelGeneration.md)
- [Credits & Giấy phép âm thanh bên thứ ba](CREDITS.md)

---

## Giấy phép và liên hệ

- **Giấy phép mã nguồn:** [TODO: chọn giấy phép mã nguồn phù hợp (ví dụ MIT / Apache 2.0 hoặc Proprietary cho repo private)]
- **Giấy phép tài nguyên âm thanh:** Sử dụng nhạc nền CC BY 4.0 (Kevin MacLeod) và SFX CC0 1.0 theo chi tiết ghi công tại [CREDITS.md](CREDITS.md).
- **Tác giả / Liên hệ:** `cuongnadev` (Cường Dev) — [cuongna.dev@gmail.com](mailto:cuongna.dev@gmail.com)
