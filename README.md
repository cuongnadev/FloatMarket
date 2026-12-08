# Float Market

**Float Market** *(Chợ Nổi Miền Tây)* là tựa game puzzle 3D nối luồng sông nước theo nhịp rời rạc (*tick-based deterministic grid*), lấy bối cảnh Chợ Nổi Miền Tây Nam Bộ với phong cách 3D Low-Poly + Toon Outline (`#2D2118`). Người chơi đặt luồng nước và Mỏ Neo trong giới hạn ngân sách (`Budget`) để dẫn 1–3 ghe chở nông sản cập đúng bến ghép vào Ghe Sỉ (`Mother`) theo thứ tự đơn hàng `1 → 2 → 3` giữa chu kỳ con nước lớn/ròng.

---

## Ảnh gameplay

![Gameplay Float Market — Màn 1 (w1-01)](docs/images/gameplay.gif)

### Ảnh chụp & Khoảnh khắc nổi bật

| Màn hình chính (`MainMenu`) | Chọn màn Chương 1 (`1-1` → `1-12`) |
| :---: | :---: |
| ![Màn hình chính Float Market](docs/images/main-menu.png) | ![Chọn màn Chương 1](docs/images/level-select.png) |
| **Màn 1 (`w1-01`) — Nối luồng sông** | **Trạng thái thắng màn (`Delivery Complete`)** |
| ![Màn 1 w1-01](docs/images/gameplay-level1.png) | ![Trạng thái thắng màn Float Market](docs/images/win-state.gif) |

---

## Trạng thái hiện tại

**Phiên bản:** `v0.1.0` — Release [`Float Market v0.1.0 — Phase 1`](https://github.com/cuongnadev/FloatMarket/releases/tag/v0.1.0) (**Phase 1 đã hoàn thành**)

- [x] **Lõi mô phỏng tất định (`GheGame.Core`):** Hỗ trợ 1–3 ghe, luồng thẳng/cong, Ngã 3 (`Merge`), Bãi Nông (`Shoal`), Gầm Cầu (`Bridge`), Mỏ Neo (`Anchor`, đợi 2 `tick`), chu kỳ Thủy triều (`2/4`) và ghép bến tuần tự `1 → 2 → 3`.
- [x] **27 Unit Tests (`Tools/CoreTests` & EditMode):** 3 test `AsciiGridParserTests` + 24 test `SimulationTests` (`T01`–`T20` và `Validator`).
- [x] **12 màn Chương 1 (`w1-01` → `w1-12`):** Dữ liệu JSON chuẩn hóa (`GheGame.Data`), tiến độ mở khóa và sao hoàn thành lưu cục bộ qua `PlayerPrefs`.
- [x] **Thế giới 3D & Custom URP 14 Shaders:** 3 shader HLSL (`FloatMarketToon.shader`, `FloatMarketWater.shader`, `FloatMarketWaterLane.shader`), chỉ dẫn bến `DockSlotMarker`, huy hiệu `BoatNumberBadge`, Camera trực giao Landscape tự căn Cramer 2×2 và chuyển cảnh mây 3 tầng Parallax (`CloudTransition`).
- [x] **Trải nghiệm chơi & Hỗ trợ:** Vẽ luồng nội suy Manhattan né bờ cát, Undo/Redo, Tua nhanh `2x`, Booster Gợi ý (`HintGhostController`), Sổ tay Luật chơi 3 Tab (`GameGuideController`), Bàn tay hướng dẫn (`TutorialHandController`), rung Haptic Android (`HapticFeedback`) và `SafeAreaFitter`.
- [x] **Âm thanh bản quyền & Đài Radio nổi 8 kênh:** 4 BGM (CC BY 4.0) + 11 SFX (CC0 1.0) nạp qua `AudioLibrary`, kênh âm Thủy triều riêng `_tideSfxSource`, và bánh xe Radio `100% Prefab + Fixed Pool` hỗ trợ thêm tối đa 3 file nhạc từ máy qua Windows Explorer / Android SAF (`FloatMarketAudioPickerFragment.java`).
- [x] **Đa ngôn ngữ Việt / Anh:** Đồng bộ `114` khóa dịch (`LocalizationKeys` / `LocalizationUtils`).

---

## Yêu cầu

- **Unity Editor:** `2022.3.62f2` *(xem `ProjectSettings/ProjectVersion.txt`)*
- **Packages chính (`Packages/manifest.json`):**
  - `com.unity.render-pipelines.universal`: `14.0.12`
  - `com.unity.textmeshpro`: `3.0.7`
  - `com.unity.ugui`: `1.0.0`
  - `com.unity.test-framework`: `1.1.33`
- **.NET SDK** *(tùy chọn, dùng khi chạy nhanh 27 unit test lõi từ terminal qua `dotnet test Tools/CoreTests`)*

---

## Cài đặt và chạy

1. Clone repository về máy:
   ```bash
   git clone https://github.com/cuongnadev/FloatMarket.git
   ```
2. Mở **Unity Hub**, chọn **Add → Add project from disk** và trỏ tới thư mục vừa clone; mở bằng phiên bản **Unity `2022.3.62f2`**.
3. Trong Unity Editor, mở scene khởi chạy chính **`Assets/Scenes/Boot.unity`** để chạy trọn vẹn luồng `Boot → MainMenu → Gameplay` *(hoặc mở trực tiếp `Assets/Scenes/MainMenu.unity` / `Assets/Scenes/Gameplay.unity` khi test nhanh từng màn)*.
4. *(Tùy chọn)* Chạy nhanh bộ Unit Test lõi ngoài Unity từ thư mục gốc repo:
   ```bash
   dotnet test Tools/CoreTests
   ```

---

## Điều khiển

*(Tổng hợp trực tiếp từ `PathDrawerInput.cs`, `GameplayRunner.cs`, `GameGuideController.cs`, `RadioWheelUI.cs` và `RadioSlotItemView.cs` — dự án dùng Unity Legacy Input Manager `activeInputHandler: 0`)*

| Thao tác / Phím | Ngữ cảnh | Chức năng |
| :--- | :--- | :--- |
| **Chuột trái / Chạm & kéo** | Edit Mode (bàn chơi) | Đặt luồng nước (tự nối Manhattan né bờ cát), chạm mảnh sẵn có để xoay / đảo `MergeOut`, kéo đâm cạnh để tạo Ngã 3, hoặc đặt/nhấc Mỏ Neo khi ở chế độ Neo |
| **Chuột phải** | Edit Mode (PC) | Xóa nhanh mảnh luồng hoặc nhấc Mỏ Neo tại ô con trỏ |
| **`Space`** | Gameplay | Chạy mô phỏng (`Play`) hoặc Dừng về chế độ chỉnh sửa (`Stop`) |
| **`F`** | Đang chạy mô phỏng | Bật / tắt chế độ Tua nhanh `2x` |
| **`Z`** | Edit Mode | Hoàn tác (`Undo`) bước chỉnh sửa gần nhất |
| **`Y`** | Edit Mode | Làm lại (`Redo`) bước vừa hoàn tác |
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
│  │  ├─ Core/              # Lõi mô phỏng thuần C# (GheGame.Core, noEngineReferences: true)
│  │  ├─ Data/              # DTO & nạp JSON màn chơi (GheGame.Data)
│  │  ├─ Game/              # View, Audio, Board 3D, Gameplay, Localization, UI (GheGame.Game)
│  │  ├─ Editor/            # Công cụ tự động Sync Audio & dựng Radio Prefab (GheGame.Editor)
│  │  ├─ Tests/EditMode/    # Bộ NUnit EditMode tests (GheGame.Tests.EditMode)
│  │  ├─ Art/               # Models 3D, Materials, Fonts, Sprites/UI và 3 Shaders URP 14
│  │  ├─ Prefabs/           # Radio Prefabs (Radio_SystemUI, RadioSlot_Item)
│  │  └─ Resources/         # Levels (w1-01..12.json), AudioLibrary.asset, Prefabs & Sprites động
│  ├─ Audio/                # 4 file nhạc nền (Music/) và 11 hiệu ứng âm thanh (SFX/)
│  ├─ Plugins/Android/      # Java Android SAF Plugin (FloatMarketAudioPickerFragment.java)
│  ├─ Scenes/               # 3 scene chính: Boot.unity, MainMenu.unity, Gameplay.unity
│  ├─ Settings/             # Cấu hình URP Asset & Renderer
│  └─ TextMesh Pro/         # Tài nguyên và shader mặc định của TextMeshPro
├─ Packages/                # manifest.json & packages-lock.json (Unity 2022.3.62f2, URP 14.0.12)
├─ ProjectSettings/         # Thiết lập Build Settings, Graphics Settings, Player Settings, Tags/Layers
├─ Tools/                   # CoreTests.csproj (dotnet test) và script Python tiền xử lý art (suy đoán)
└─ docs/                    # Tài liệu thiết kế (chỉ theo dõi docs/GDD.md và docs/images/ trên Git)
```

---

## Roadmap

- **Phase 1 (`v0.1.0` — Đã hoàn thành):** Hoàn thiện lõi mô phỏng tất định + 27 Unit Tests, 12 màn Chương 1, đồ họa 3D Low-Poly Toon + URP shaders, hiệu ứng VFX/Haptic, Sổ tay 3 Tab, đa ngôn ngữ Việt/Anh, âm thanh bản quyền và Đài Radio nổi 8 kênh đa nền tảng.
- **Phase 2 trở đi *(xem chi tiết tại `docs/GDD.md`)*:**
  - Bổ sung World 2 (*Phố cổ Hội An*) và World 3 (*Vịnh Hạ Long*), mở rộng cơ chế cần gạt/cửa cống điều tiết thủy triều.
  - Hệ thống chấm **1–3 Sao theo Par Budget**, Cloud Save và chia sẻ màn chơi cộng đồng.
  - Xây dựng **Level Editor GUI**, dữ liệu hóa kịch bản Tutorial/Localization ra JSON và bổ sung công tắc tắt/mở Haptic trên UI Settings.
  - Tối ưu build Mobile (SpriteAtlas, nén texture 3D Tripo, GPU Instancing, gỡ package thừa khỏi `manifest.json`) và chuẩn bị phát hành Store.
  - [TODO: chốt timeline cụ thể và mốc phát hành chính thức cho từng platform]

---

## Đóng góp

- **Quy ước commit:** Sử dụng tiền tố rõ ràng theo loại thay đổi (`feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`), mô tả ngắn gọn phạm vi sửa.
- **Quy ước branch:** Nhánh chính `master`; các tính năng hoặc bản sửa mới nên tách từ `master` theo mẫu `feat/<mo-ta>`, `fix/<mo-ta>`, `docs/<mo-ta>`.
- **Kiểm tra trước khi commit:** Nếu có chỉnh sửa logic trong `Assets/_Game/Core/`, bắt buộc chạy `dotnet test Tools/CoreTests` đảm bảo `27/27` test pass và giữ `GheGame.Core` không tham chiếu `UnityEngine`/`UnityEditor`.

---

## Tài liệu

- [Game Design Document (GDD)](docs/GDD.md)
- [Credits & Giấy phép âm thanh bên thứ ba](CREDITS.md)

---

## Giấy phép và liên hệ

- **Giấy phép mã nguồn:** [TODO: chọn giấy phép mã nguồn phù hợp (ví dụ MIT / Apache 2.0 hoặc Proprietary cho repo private)]
- **Giấy phép tài nguyên âm thanh:** Sử dụng nhạc nền CC BY 4.0 (Kevin MacLeod) và SFX CC0 1.0 theo chi tiết ghi công tại [CREDITS.md](CREDITS.md).
- **Tác giả / Liên hệ:** `cuongnadev` (Cường Dev) — [cuongna.dev@gmail.com](mailto:cuongna.dev@gmail.com)
