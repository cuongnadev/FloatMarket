# Game Design Document (GDD) — Float Market (v0.1.0)

> **Phiên bản tài liệu:** `v0.1.0` — **Phase 1 Complete** *(Đối chiếu trực tiếp từ mã nguồn Phase 1, `PROJECT_SPEC.md` và `CREDITS.md`)*  
> **Release hiện tại:** `Float Market v0.1.0 — Phase 1` · **Contributor:** `cuongnadev` (Cường Dev)

---

## 1. Tổng quan

| Hạng mục | Thông tin xác nhận trong dự án |
| :--- | :--- |
| **Tên game** | **Float Market** *(Chợ Nổi Miền Tây)* |
| **Phiên bản / Giai đoạn** | `v0.1.0` — Hoàn thành **Phase 1** |
| **Thể loại** | 3D *tick-based deterministic grid puzzle* (giải đố chiến thuật nối luồng sông nước theo nhịp rời rạc) |
| **Nền tảng mục tiêu** | **Android** (`com.floatmarket.game`, API Level 22–34+), **PC Landscape** (`com.devtribestudio.floatmarket`, chuẩn `1920×1080`) *(iOS `com.devtribestudio.floatmarket` có cấu hình trong `ProjectSettings` và thuộc phạm vi dự kiến trong `PROJECT_SPEC.md`, [TODO: xác minh kiểm thử và cấu hình build trên iOS thật])* |
| **Đối tượng người chơi** | Người chơi yêu thích game giải đố thư giãn (*casual & puzzle fans*, tương tự *Railbound*, *Cosmic Express*, *Golf Peaks*, *Monument Valley*) |
| **Ngôn ngữ hỗ trợ** | Tiếng Việt (mặc định) & Tiếng Anh (`114` khóa dịch đồng bộ) |

**Tóm tắt:** *Float Market* đưa người chơi vào vai người điều phối luồng ghe xuồng trên Chợ Nổi Miền Tây Nam Bộ, đặt các đoạn luồng nước và Mỏ Neo trong giới hạn `Budget` để dẫn các ghe chở nông sản ghép bến vào Ghe Sỉ (`Mother`) theo đúng thứ tự đơn hàng `1 → 2 → 3`. Điểm nhấn chiến thuật nằm ở nhịp **Con Nước** (Nước Lớn / Nước Ròng) luân phiên theo từng `tick`, quyết định trực tiếp việc ghe có thể vượt qua Bãi Nông hay chui lọt Gầm Cầu an toàn hay không.

---

## 2. Ý tưởng và trải nghiệm

### 2.1 Cảm xúc người chơi mục tiêu
- **Thư giãn, mộc mạc (*Cozy*):** Không tính giờ đếm ngược, không trừ điểm khi sai và cho phép thử lại ngay trên bộ luồng đang vẽ (nút **Dừng / Sửa lại** giữ nguyên mảnh đã đặt).
- **Minh bạch, công bằng (*Zero RNG*):** Không có yếu tố ngẫu nhiên trong luật mô phỏng; người chơi hoàn toàn có thể nhẩm nhịp và tính trước kết quả từng `tick` trước khi bấm Chạy.
- **Thất bại dễ chịu (*Fail Forward*):** Khi xảy ra sự cố, game tập trung phản hồi đa giác quan (rung camera nhẹ, lắc ghe, 2 vòng sóng đỏ, icon cảnh báo 3D Billboard tại `FailCell` và câu giải thích rõ nguyên nhân) để người chơi hiểu ngay chỗ cần sửa.

### 2.2 Điểm khác biệt (USP)
1. **Bản sắc Chợ Nổi Miền Tây Nam Bộ:** Ba chiếc ghe nhỏ mang màu sắc tương phản và gắn **cây bẹo** treo nông sản đặc trưng tiến vào **Ghe Sỉ (`G`)** mang biển **"ĐÍCH" / "GOAL"**, đặt trong không gian sông nước phù sa, cù lao dừa và cầu gỗ.
2. **Thủy triều theo nhịp `tick` (Nước Lớn / Nước Ròng):** Luật con nước luân phiên tác động đồng thời lên hai loại chướng ngại đối nghịch (**Bãi Nông** chỉ qua lúc Nước Lớn vs **Gầm Cầu** chỉ chui lúc Nước Ròng), kết hợp **Mỏ Neo** trì hoãn đúng `2` `tick` để căn nhịp hoặc nhường làn tại **Ngã 3 (`Merge`)**.
3. **Đài Radio nổi phong cách AssistiveTouch:** Cho phép chuyển mượt giữa 4 bản nhạc nền mặc định hoặc nạp tối đa 3 file nhạc cá nhân trực tiếp từ thiết bị (`.mp3`/`.ogg`/`.wav`, ≤ `15 MB`) qua Windows Explorer / Android SAF mà không gián đoạn quá trình chơi.

---

## 3. Lối chơi

### 3.1 Luồng Scene & Core Loop 5 giai đoạn

Dự án vận hành trên **3 Scene** theo thứ tự trong `EditorBuildSettings`: `Boot.unity` → `MainMenu.unity` ↔ `Gameplay.unity` (kèm hiệu ứng chuyển cảnh mây 3 tầng `CloudTransition` và `AudioManager` tồn tại xuyên suốt qua `DontDestroyOnLoad`).

Trong `Gameplay.unity`, một màn chơi vận hành theo **vòng lặp 5 giai đoạn**:
1. **Khởi tạo màn (`BoardBuilder3D.BuildLevel`):** Nạp JSON từ `Resources/Levels/`, dựng mặt sông, địa hình, khung bến ghép `DockSlotMarker`, ghe con, Ghe Sỉ (`G`), tự căn Camera trực orthogonal theo vùng ô chơi được, đặt thủy triều ở `tick = 0` và tự bật Sổ tay hướng dẫn (`GameGuideController`) 1 lần duy nhất ở màn cột mốc (`w1-01`, `w1-06`, `w1-08`).
2. **Pha Vẽ luồng — Edit Mode (`PathDrawerInput`):** Người chơi chạm/kéo vẽ luồng lên ô nước trống (`.`), chạm mảnh sẵn có để xoay hướng, kéo đâm cạnh bên luồng 2 cạnh để nâng cấp thành **Ngã 3 (`Merge`)**, chuyển chế độ **Xóa** hoặc thả **Mỏ Neo** trên luồng thẳng; hỗ trợ Undo/Redo toàn phần (`BoardSnapshot`), Booster Gợi ý (`HintGhostController`) và Bàn tay hướng dẫn (`TutorialHandController`).
3. **Mô phỏng lõi tất định (`Simulation.Run`):** Khi bấm nút La bàn **Chạy (`Play`)** (hoặc `Space`), tầng `GheGame.Core` đóng gói `Placement` và chạy trọn vẹn toàn bộ ván chơi trong `< 1 ms`, sinh ra danh sách `Frame` đầy đủ.
4. **Phát lại hoạt ảnh 3D (`GameplayRunner`):** Nội suy chuyển động ghe trên trục thời gian liên tục `globalTau` qua nửa ô và cung tròn `R = 0.5` theo tiếp tuyến (hỗ trợ tua nhanh `2x`), nghiêng mạn vào cua (`curveBankAngle = 8.5°`), đổi màu & cao độ mặt sông/Bãi Nông theo pha triều và phát SFX sóng sông trên kênh riêng `_tideSfxSource` (chỉ ở màn có `HasTideObstacles`).
5. **Kết thúc lượt (`Won` / `Failed`):**
   - **Thắng (`Outcome.Won`):** Lưu tiến trình/sao màn (`GameSession`), Ghe Sỉ kéo cả đoàn rời bến về hướng Đông (`PlayVictoryDepartureRoutine`), chuyển sang màn tiếp theo hoặc mở `Panel_Victory` khi hoàn thành màn `w1-12`.
   - **Thua (`Outcome.Failed`):** Dừng âm thủy triều (`StopTideSfx`), kích hoạt rung camera, lắc ghe, vòng sóng đỏ, icon cảnh báo 3D và Toast báo lý do lỗi cụ thể; người chơi bấm Dừng để quay lại Edit Mode sửa tiếp.

### 3.2 Vòng lặp mô phỏng theo `tick` (7 bước bất biến)

Tại mỗi bước `tick` ($t \to t + 1$) trong `Simulation.Run`, toàn bộ các ghe (duyệt theo thứ tự `N` tăng dần `1 → 2 → 3`) thực hiện tuần tự 7 bước:
1. **Bước 1 — Ghe đã cập bến & Đợi Mỏ Neo:** Ghe có `Docked == true` hoặc `Wait > 0` (trừ `Wait` đi `1`) sẽ đứng yên tại chỗ; các ghe còn lại đặt `IsMoving = true`.
2. **Bước 2 — Ý định di chuyển & Kết nối luồng:** Tính ô đích $Dest = Pos + Heading$ và cạnh đi vào $inSide = Heading.\text{Opp}()$. Nếu ngoài biên hoặc gặp `Bank`/`Empty`/`Mother` → `BrokenChannel`. Nếu là `Channel` 2 cạnh phải chứa `inSide`; nếu là `Merge` 3 cạnh phải thuộc 2 nhánh vào (không đi ngược vào `MergeOut` trừ khi có `SwitchOut` khớp chiều) → sai thì báo `WrongSide`.
3. **Bước 3 — Kiểm tra Con Nước tại `nextTick`:** Tính `IsHighTide = (nextTick % TidePeriod) < TideHigh`. Nếu vào `Shoal` khi `!nextHighTide` → `RanAground`; nếu vào `Bridge` khi `nextHighTide` → `HitBridge`.
4. **Bước 4 — Kiểm tra Va chạm (`Collision`):** Chặn 3 trường hợp: (a) đâm vào ghe đang đứng yên (`Wait > 0` hoặc `Docked`); (b) 2 ghe cùng chọn 1 ô `Dest`; (c) 2 ghe đi ngược chiều đổi chỗ trực diện (`a.Dest == other.Pos && other.Dest == a.Pos`). *(Đi nối đuôi vào ô ghe trước vừa rời đi trong cùng tick là hợp lệ).*
5. **Bước 5 — Dịch chuyển & Kích hoạt Mỏ Neo:** Cập nhật `Pos = Dest`, `Heading = NextHeading`. Nếu `Pos` có Mỏ Neo → gán `Wait = CoreConstants.AnchorWaitTicks` (`2`).
6. **Bước 6 — Ghép bến & Kiểm tra Đơn hàng (`1 → 2 → 3`):** Duyệt tuần tự `Slots[0..n-1]` từ ô sát `Mother` nhất trở ra kèm cờ `prevAllDocked`: chỉ khi mọi bến trước đã `Docked == true`, ô hiện tại mới kiểm hướng (`occupant.Heading == requiredDir`, sai → `WrongSide`) và số ghe (`occupant.N == requiredOrder`, sai → `WrongOrder`) để đánh dấu `Docked = true`, `Wait = 0`.
7. **Bước 7 — Chụp `Frame` & Kết quả:** Lưu `Frame(nextTick, nextHighTide, boats)`. Nếu mọi ghe đã `Docked` → `Outcome.Won`; nếu hết `MaxTicks` chưa xong → `FailReason.Timeout` (tại `MaxTicks + 1`).

**Quy tắc phân xử xung đột lỗi (Arbitration Rule):** Lỗi ở bước nhỏ hơn được ưu tiên trước; nếu cùng một bước, ưu tiên ghi nhận lỗi gắn với ghe có số hiệu `N` nhỏ hơn; thất bại luôn được ưu tiên hơn thắng.

### 3.3 Thực thể, Hằng số & Cơ chế chính

- **Hằng số chuẩn (`Assets/_Game/Core/CoreConstants.cs`):**
  - `AnchorWaitTicks = 2` *(số nhịp ghe đứng chờ khi vào ô có Neo)*
  - `DefaultTidePeriod = 4` *(chu kỳ lặp lại của Con Nước)*
  - `DefaultTideHigh = 2` *(2 tick đầu mỗi chu kỳ `0, 1, 4, 5...` là Nước Lớn; `2, 3, 6, 7...` là Nước Ròng)*
  - `DefaultMaxTicks = 64` *(trần số nhịp tối đa trước khi báo `Timeout`)*
  - `MaxBoats = 3` *(số ghe con tối đa mỗi màn)*
- **Thực thể chính:**
  - **Ghe con (`Boat`):** `1–3` chiếc đánh số `1, 2, 3` (Đỏ / Vàng / Xanh), gắn cây bẹo chở nông sản trên mũi.
  - **Ghe Sỉ (`Mother` / ký hiệu `G`):** Điểm đích cuối sông có gắn biển vàng **"ĐÍCH" / "GOAL"**.
  - **Bến ghép (`DockSlot`):** `1–3` ô nằm thẳng hàng trước `G`, hiển thị bằng khung nét đứt đánh số `DockSlotMarker` (đổi sang xanh ngọc khi ghe ghép đúng).
  - **Ngân sách (`Budget`):** Gồm tổng mảnh luồng người chơi được phép đặt (`straight + curve` — hỗ trợ kéo tạo Ngã 3) và số lượng **Mỏ Neo (`anchor`)** riêng. *(Ghi chú: trong code `Validator.ValidatePlacement` và `PathDrawerInput`, mảnh thẳng/cong dùng chung ngân sách gộp `MaxTotalBudget = straight + curve` để hỗ trợ nâng cấp linh hoạt sang Ngã 3).*
- **Hệ thống hỗ trợ chơi:**
  - **Booster Gợi ý (`HintGhostController`):** Mở tối đa `2` mảnh/neo tiếp theo từ `solution` bằng chuỗi chấm vàng chạy sóng; **miễn phí vô hạn (`FREE`) ở 3 màn đầu (`w1-01..w1-03`)**, từ màn 4 dùng kho lượt (`5` lượt khởi đầu, thưởng `+1` mỗi khi mở khóa màn mới).
  - **Sổ tay Luật chơi 3 Tab (`GameGuideController`):** Tự động mở 1 lần duy nhất tại `w1-01` (Tab Cơ bản), `w1-06` (Tab Thủy triều), `w1-08` (Tab Mỏ Neo); mở lại được bất kỳ lúc nào qua nút `Btn_Guide`.
  - **Bàn tay Hướng dẫn (`TutorialHandController`):** Hiện chỉ dẫn tương tác khi rảnh tay `0.85s` ở các màn cột mốc `w1-01`, `w1-02`, `w1-03`, `w1-08`.

### 3.4 Mục tiêu, Điều kiện Thắng & Thua

- **Mục tiêu & Thắng (`Outcome.Won`):** Dẫn tất cả ghe con cập đúng bến theo thứ tự `1 → 2 → 3` và đúng hướng mũi `inDir` hướng vào Ghe Sỉ `G` trong giới hạn `Budget` và `MaxTicks`.
- **Thất bại (`Outcome.Failed`)** ứng với 7 giá trị lỗi trong `FailReason` (`None` là trạng thái không lỗi):
  - `BrokenChannel`: Đi ra ngoài lưới, đâm vào bờ đất `#`, ô trống `.` hoặc đâm thẳng vào `G` không qua bến.
  - `WrongSide`: Đi vào cạnh đóng của luồng, đi ngược đầu ra `MergeOut` không có `SwitchOut`, hoặc vào bến sai hướng `inDir`.
  - `RanAground`: Bước vào Bãi Nông (`Shoal`) lúc **Nước Ròng**.
  - `HitBridge`: Bước vào Gầm Cầu (`Bridge`) lúc **Nước Lớn**.
  - `Collision`: Hai ghe chung ô đích, đổi chỗ trực diện hoặc đâm vào ghe đang thả Neo / đã cập bến.
  - `WrongOrder`: Vào đúng ô bến đang mở lượt nhưng sai số thứ tự ghe (`N != requiredOrder`).
  - `Timeout`: Quá `MaxTicks` (`64`) mà chưa đủ ghe cập bến.

### 3.5 Tiến trình 12 màn Chương 1 (Dữ liệu thực tế trên đĩa)

Kiểm tra trực tiếp 12 file JSON trong `Assets/_Game/Resources/Levels/w1-01.json` → `w1-12.json` cho thấy toàn bộ 12 màn hiện hành đều dùng chu kỳ thủy triều `2/4` và **không dùng Ngã 3 cố định** (`merges: []`); người chơi tự kéo tạo Ngã 3 từ màn `w1-03`:

| Mã | Tên màn (JSON) | Kích thước | Số ghe | Budget (`Thẳng / Cong / Neo`) | Chướng ngại & Cơ chế trọng tâm |
| :--- | :--- | :---: | :---: | :---: | :--- |
| `w1-01` | Chuyến Hàng Đầu Tiên | `7×6` | `1` | `4 / 0 / 0` | Làm quen vẽ luồng thẳng; tự bật Sổ tay Tab 1; Bàn tay HD & Hint `FREE` |
| `w1-02` | Khúc Cua Đầu Tiên | `7×6` | `1` | `5 / 2 / 0` | Vẽ khúc cua `90°` vòng qua cù lao dừa (Bàn tay HD & Hint `FREE`) |
| `w1-03` | Ghe Trước Ghe Sau | `7×6` | `2` | `6 / 2 / 0` | Kéo đâm 2 luồng tự tạo **Ngã 3** nhập làn `1 → 2` (Bàn tay HD & Hint `FREE`) |
| `w1-04` | Nhường Đường Kẻo Đụng | `7×6` | `2` | `5 / 3 / 0` | Căn chiều dài đường để Ghe 1 nhập bến trước Ghe 2 |
| `w1-05` | Ngã Ba Sông Hậu | `8×6` | `3` | `5 / 4 / 0` | Điều phối cả **3 ghe (Đỏ - Vàng - Xanh)** về bến `1 → 2 → 3` |
| `w1-06` | Canh Nước Lớn | `7×6` | `1` | `1 / 4 / 0` | Giới thiệu **Bãi Nông (`s`)** & Tide Gauge; tự bật Sổ tay Tab 2 |
| `w1-07` | Chui Gầm Cầu | `8×6` | `2` | `6 / 4 / 0` | Giới thiệu **Gầm Cầu (`b`)** cho 2 ghe cùng canh Nước Ròng |
| `w1-08` | Thả Neo Đợi Nước | `7×6` | `1` | `2 / 0 / 1` | Giới thiệu **Mỏ Neo** vượt đồng thời `s` và `b`; tự bật Sổ tay Tab 3; Bàn tay HD |
| `w1-09` | Nhường Bến Bằng Mỏ Neo | `7×6` | `2` | `4 / 1 / 1` | Đặt Neo giữ nhịp Ghe 2 để Ghe 1 vượt lên ghép bến trước |
| `w1-10` | Lớn Ròng Hội Tụ | `8×6` | `2` | `6 / 2 / 1` | Phối hợp 2 nhánh qua cả Bãi Nông (`s`), Gầm Cầu (`b`), Ngã 3 & Mỏ Neo |
| `w1-11` | Chợ Nổi Đông Vui | `8×6` | `3` | `8 / 2 / 1` | Điều phối 3 ghe qua nhiều ngã rẽ kèm 1 Mỏ Neo theo thứ tự `1 → 2 → 3` |
| `w1-12` | Bến Bình Minh | `9×6` | `3` | `8 / 2 / 2` | Màn tổng kết Chương 1: 3 ghe + 2 Mỏ Neo + Bãi Nông (`s`) + Cầu dọc (`B`) |

> *(Ghi chú đối chiếu: Dàn bài ban đầu trong `PROJECT_SPEC.md` Mục 7 xếp 2 ghe ở Level 4, hợp lưu cố định ở Level 5, Shoal ở Level 7, Bridge ở Level 8 và Anchor ở Level 9; khi triển khai thực tế Phase 1, lộ trình đã được nén nhịp sớm hơn từ `w1-03` và chuyển Ngã 3 sang cho người chơi tự kéo tạo.)*

---

## 4. Thế giới và câu chuyện

- **Bối cảnh:** Lấy cảm hứng từ **Chợ Nổi Miền Tây Nam Bộ**, nơi các ghe hàng chở nông sản địa phương (dưa hấu, khóm/dứa) treo trên cây bẹo trước mũi ghe tập kết về Ghe Sỉ thu mua lớn ở cuối bến sông. Không gian môi trường gồm mặt sông phù sa chuyển màu theo con nước lớn/ròng, cù lao cát trồng dừa đung đưa theo gió (`AmbientBoardMotion`), cầu gỗ dân sinh và cọc cừ tràm/phao tiêu dọc hai bên luồng nước.
- **Nhân vật & NPC:** `[TODO: xác định tên, vai trò và tạo hình nhân vật/NPC (nếu có người lái ghe, thương lái Ghe Sỉ hay nhân vật dẫn chuyện) — hiện chưa có nhân vật có tên trong code và PROJECT_SPEC.md]`
- **Cốt truyện & Lore mở rộng:** `[TODO: xây dựng cốt truyện nền, lời thoại dẫn chương hoặc mô tả bối cảnh cho từng World (Miền Tây, Hội An, Vịnh Hạ Long) — hiện tại mới có tên màn và gợi ý ngắn theo level]`

---

## 5. Phong cách nghệ thuật và âm thanh

### 5.1 Phong cách đồ họa & Render Pipeline (URP 14)

- **3D Low-Poly + Toon Outline (`Assets/_Game/Art/Shaders/FloatMarketToon.shader`):**
  - Sử dụng **3 Pass**: `ForwardLit` (`UniversalForward`, chia 2 mảng sáng–tối theo `_ShadowThreshold = 0.45`, `_ShadowSmoothness = 0.02` và nhận bóng đổ cascade từ Main Light), `Outline` (`SRPDefaultUnlit`, `Cull Front` theo kỹ thuật **Inverted Hull** vẽ viền nét mực `#2D2118` với độ dày `_OutlineWidth = 0.012`), và `ShadowCaster` để các ghe/cầu/dừa đổ bóng lên mặt sông.
  - Hỗ trợ vừa tô màu phẳng qua `_BaseColor`, vừa bật texture gốc (`_UseTexture`) cho các model xuất từ Tripo (`Assets/_Game/Art/Models/`: `Anchor`, `Bank_Palm`, `Boat_Small`, `Bridge`, `Mother_Boat`, `Pole_Pineapple`, `Pole_Watermelon`).
  - *(Ghi chú đối chiếu: `PROJECT_SPEC.md` ghi mã viền mực `#1E1B18` và dùng `MaterialPropertyBlock` thuần màu phẳng; code thực tế chuẩn hóa viền `#2D2118` đồng bộ với HUD và dùng 9 `Material` riêng `Mat_*.mat` trong `Assets/_Game/Art/Materials/` kết hợp texture từ Tripo).*
- **Shader Mặt sông & Luồng nước:**
  - `FloatMarketWater.shader` (`"FloatMarket/ToonWater"`): Vẽ mặt sông theo `positionWS.xz` với 2 tầng `FbmWater`/`ValueNoise` kéo giãn theo dòng chảy `+X`, giữ tốc độ pha cố định theo `_FlowSpeed = 0.22` và chỉ dùng `_TideLerp` (`0 ↔ 1`) để chuyển màu giữa Nước Lớn / Nước Ròng kèm lộ nhẹ vân cát phù sa đáy sông `_SandBedColor`.
  - `FloatMarketWaterLane.shader` (`"FloatMarket/WaterLane"`): Áp lên sprite luồng nước bán trong suốt (`Blend SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`), tạo ánh sáng lấp lánh chạy dọc luồng qua mặt nạ `isTranslucentWater` nhằm giữ nguyên độ rực của phao đỏ và cọc tre.
  - Cả 3 custom shader và `Sprites/Default` đều được khai báo trong `ProjectSettings/GraphicsSettings.asset` (`m_AlwaysIncludedShaders`) để không mất shader khi đóng gói build.
- **Camera, Chỉ dẫn thế giới & UI:**
  - **Camera trực giao Landscape (`BoardBuilder3D.SetupCamera`):** Góc nghiêng `cameraPitch = 46°`, `cameraYaw = 12°`, tự quét vùng ô chơi được (bỏ viền `#` dư thừa) và giải hệ Cramer 2×2 để tối ưu kích thước bàn chơi trên các tỉ lệ màn hình ngang (`4:3` → `20:9`). *(Ghi chú: `PROJECT_SPEC.md` dự kiến góc `52° / 25°`, đã tinh chỉnh về `46° / 12°` trong code để giảm méo phối cảnh và tăng diện tích hiển thị).*
  - **Chỉ dẫn đa phương thức & Chống mù màu:** Các ghe phân biệt bằng 3 màu tương phản Đỏ (`Ghe 1`), Vàng (`Ghe 2`), Xanh dương (`Ghe 3`), huy hiệu số trên mui (`BoatNumberBadge`), khung bến `DockSlotMarker` cùng màu, và cây bẹo nông sản. `[TODO: bổ sung model 3D Pole_Cabbage cho Ghe 3 — hiện trong Assets/_Game/Resources/Prefabs/ mới có Pole_Watermelon và Pole_Pineapple, còn icon_cabbage.png mới có ở sprite UI dự phòng]`
  - **UI & Chuyển cảnh:** Chuyển cảnh mây bông 3 tầng Parallax (`CloudTransition`, `cloud_puff_1..3`), HUD bọc khung gỗ kem `btn_hud_slot` (`Transition.None`) giữ độ tương phản khi vô hiệu nút, `SafeAreaFitter` né tai thỏ và Popup tre `1320×920` cho Sổ tay 3 Tab. `[TODO: kiểm tra và bổ sung spriteBorder 9-slice nếu cần scale nét viền tre cho 36 sprite trong Assets/_Game/Art/Sprites/UI/Sliced/, vì hiện chỉ có radio_pill_white.png được cấu hình border 9-slice trong .meta]`

### 5.2 Hệ thống Âm thanh & Đài Radio nổi

- **Kiến trúc `AudioManager` (`DontDestroyOnLoad`):** Thay cho mô hình Audio Mixer Bus trong `PROJECT_SPEC.md`, code quản lý trực tiếp 4 `AudioSource`: 2 kênh `_bgmA` / `_bgmB` phục vụ Crossfade mượt `0.75s`, `_sfxSource` cho UI/gameplay SFX (`Preload` + `ForceToMono`), và **`_tideSfxSource` riêng (`priority = 160`)** chỉ phát ở màn có `HasTideObstacles` với cơ chế tự `Stop()` chống chồng âm và hạ gain khi tua `2x`.
- **Tài nguyên âm thanh bản quyền thật (`CREDITS.md` & `AudioLibrary.asset`):**
  - **4 BGM (`CC BY 4.0`, `Streaming`):** *Senbazuru*, *Eastern Thought*, *Carefree*, *Bossa Antigua* — Kevin MacLeod (`incompetech.com`).
  - **11 SFX (`CC0 1.0`):** Gồm click UI, đặt/xóa luồng, hết ngân sách, thả neo, ghép bến, thắng, thua, chuyển cảnh mây (`Kenney`, `Freesound`) và cặp sóng sông `sfx_tide_high.wav` / `sfx_tide_low.wav` (`0.52s`, `RandomMind` — OpenGameArt).
- **Đài Radio nổi (`RadioService` + `RadioWheelUI`):** Dựng 100% từ Prefab (`Radio_SystemUI.prefab` + `RadioSlot_Item.prefab`) với Fixed Pool 8 ô (4 mặc định, 3 slot tùy chỉnh lưu tại `persistentDataPath/CustomRadio/` + `radio_manifest.json`, 1 nút `+`), hỗ trợ đổi tên, thay file, xóa, ẩn/hiện bài mặc định và đồng bộ âm lượng 2 chiều với MainMenu Settings.

---

## 6. Công nghệ

| Thành phần | Công nghệ / Thông số thực tế |
| :--- | :--- |
| **Engine & Render** | Unity **`2022.3.62f2`**, Universal Render Pipeline (**`URP 14.0.12`**), `TextMeshPro 3.0.7`, `uGUI 1.0.0`, C# `9.0`, Color Space `Linear` |
| **Input & Build Target** | Legacy Input Manager (`activeInputHandler: 0`), khóa màn hình Landscape (`Left / Right`), Android `IL2CPP` (`ARMv7 + ARM64`, Min SDK API 22) & PC Standalone |
| **Phân tầng Assembly (`.asmdef`)** | 5 Assembly Definition: **`GheGame.Core`** (`noEngineReferences: true`), **`GheGame.Data`**, **`GheGame.Game`**, **`GheGame.Editor`** (`Editor` only), **`GheGame.Tests.EditMode`** (`nunit.framework.dll`) |
| **Unit Testing** | **`Tools/CoreTests/CoreTests.csproj`** (`net10.0`, NUnit `3.14.0`) + **`Assets/_Game/Tests/EditMode/`**: **27 test** (3 test parser + 24 test `Simulation` T01–T20 & `Validator`) chạy độc lập ngoài Unity |
| **Android Java Plugin** | [`Assets/Plugins/Android/FloatMarketAudioPickerFragment.java`](../Assets/Plugins/Android/FloatMarketAudioPickerFragment.java) — `Fragment` sử dụng Android Storage Access Framework (`ACTION_OPEN_DOCUMENT`) chạy nền `Thread`, kiểm tra định dạng & giới hạn `15 MB` rồi chép vào file staging trong `persistentDataPath`, trả kết quả qua `UnityPlayer.UnitySendMessage` cho `NativeAudioFilePicker.cs` mà không cần xin quyền đọc toàn bộ bộ nhớ |
| **Công cụ Python trong `Tools/` *(suy đoán từ mã nguồn)*** | • [`Tools/generate_river_sprites.py`](../Tools/generate_river_sprites.py): *(suy đoán dựa trên đọc code)* dùng `Pillow` vẽ procedural ở `1024×1024` rồi downsample LANCZOS về `256×256` để tạo các sprite lưới nước, triều và luồng trong `Resources/Sprites/Board/` cùng 5 icon HUD bổ sung ban đầu trong `Art/Sprites/UI/Sliced/`.<br>• [`Tools/optimize_models.py`](../Tools/optimize_models.py): *(suy đoán dựa trên đọc code)* dùng `trimesh`, `pymeshlab` và `Pillow` để chuyển `.glb` thô từ `RawModels_GLB/` sang `.obj` tối ưu số tam giác (`5,000–10,000` tris), sửa tham số `Kd`/`Ks` file `.mtl` và thu nhỏ texture ≤ `1024px` vào `Assets/_Game/Art/Models/`. |
| **Editor Automation** | `AudioAssetSetupEditor.cs` (tự động cấu hình Import Audio/Sprite & sync `AudioLibrary.asset`) và `RadioPrefabBuilderEditor.cs` (dựng 2 Prefab Radio & nối Scene 1-click) |
| **Lưu trữ cục bộ** | **11 khóa `PlayerPrefs`** (`UnlockedCount`, `Cleared_<id>`, `HintBoosters`, `BgmVolume`, `SfxVolume`, `HapticEnabled`, `Language`, `GuideSeen_Basics/Tide/Anchor`, `RadioTrackId`) + file `radio_manifest.json` |

---

## 7. Phạm vi và kế hoạch

### 7.1 Phase 1 (`v0.1.0` — Đã hoàn thành)
- Lõi mô phỏng `GheGame.Core` tất định + `27/27` Unit Test chạy qua `dotnet test Tools/CoreTests`.
- Trọn vẹn **12 màn Chương 1 (`w1-01..w1-12`)** với độ khó tăng tiến qua đủ cơ chế (thẳng, cua, Ngã 3 tự tạo, 1–3 ghe, Bãi Nông, Gầm Cầu, Mỏ Neo).
- Thế giới 3D Chợ Nổi với 3 custom shader URP 14, chuyển cảnh mây 3 tầng Parallax, HUD độ tương phản cao, Safe Area, Sổ tay 3 Tab, Bàn tay hướng dẫn và Booster Gợi ý.
- Hệ thống âm thanh bản quyền CC BY 4.0 / CC0 1.0, đa ngôn ngữ Việt/Anh (`114/114` khóa), Đài Radio nổi 8 kênh đa nền tảng (Windows Win32 + Android SAF + Editor) và phát hành bản thử nghiệm `Float Market v0.1.0 — Phase 1` (APK).

### 7.2 Phase 2 trở đi (Từ `PROJECT_SPEC.md` & Nợ kỹ thuật trong code)
- **Mở rộng nội dung *(từ `PROJECT_SPEC.md`)*:**
  - World 2: Phố cổ Hội An (chế độ ban đêm, thuyền hoa đăng, đèn lồng).
  - World 3: Vịnh Hạ Long (hang động, đá vôi, ngã rẽ thủy triều ngầm).
  - Cơ chế mở rộng: cần gạt nước / cửa cống điều tiết thủy triều thủ công; hệ thống **1–3 Sao theo Par Budget**; **Community Level Sharing** và **Cloud Save**.
- **Tối ưu hiệu năng & kiến trúc *(từ rà soát kỹ thuật Phase 1)*:**
  - Nén texture Tripo (`512`/`1024px`), tạo **SpriteAtlas** cho `Sprites/UI/Sliced/`, bật GPU Instancing cho `Bank_Palm` và chỉnh URP Shadowmap giảm dung lượng APK/RAM.
  - Gỡ các package chưa dùng khỏi `Packages/manifest.json` qua Package Manager (`visualscripting`, `timeline`, `terrain`, `vehicles`, `vr`, `xr`).
  - Dữ liệu hóa kịch bản `TutorialHandController`, điều kiện tự bật `GameGuideController` và bảng dịch sang JSON để dễ mở rộng thêm chương mới & ngôn ngữ thứ 3.
  - Xây dựng **Level Editor GUI (`EditorWindow`)** có khả năng vẽ & lưu lời giải `solution` JSON trực tiếp trong Unity Editor.
  - Bổ sung công tắc bật/tắt `HapticFeedback.Enabled` lên giao diện `Panel_Settings` (code backend đã có `PlayerPrefs`, UI Settings chưa gắn nút).
- `[TODO: chốt mốc thời gian cụ thể (timeline), nguồn nhận thêm Hint Booster sau khi hết 5 lượt đầu và kế hoạch phát hành / mô hình kinh doanh chính thức trên Google Play, Apple App Store và Steam]`

---

## 8. Rủi ro

| Hạng mục rủi ro | Loại | Mô tả & Tác động |
| :--- | :---: | :--- |
| **Chưa có GUI Level Editor trực quan** | Công cụ | Thêm màn mới hiện phải biên tập thủ công chuỗi ASCII & `solution` trong JSON, dễ sai tọa độ khi mở rộng Chương 2–3. |
| **Cấu hình Scene/Sprite còn sai lệch nhẹ** | Kỹ thuật | `Gameplay.unity` còn serialize `maxToastTextWidth: 860` trong khi code `GameplayHUDController.cs` đặt mặc định `700f`; toàn bộ `36/36` PNG trong `UI/Sliced/` đang có `spriteBorder: {0,0,0,0}`. |
| **Dung lượng APK & bộ nhớ Mobile** | Hiệu năng | File `.apk` v0.1.0 khoảng `80.44 MB`; texture 3D Tripo và các module/package chưa gỡ trong `manifest.json` có thể làm tăng kích thước build và RAM trên máy Android cấu hình thấp. |
| **Kiểm chứng thiết bị thật** | QA / Thiết bị | `[TODO: kiểm thử đầy đủ trên thiết bị Android thật (API 22–34+, tai thỏ Safe Area, rung Haptic, Android SAF chọn/hủy nhạc ≤ 15 MB) và bản iOS / PC thật sau các đợt tinh chỉnh cuối]` |
| **Phát hành Store & Pháp lý** | Phát hành | `[TODO: chuẩn bị Release Keystore riêng (tuyệt đối không đưa vào Git), hoàn thiện Privacy Policy (nếu thêm Cloud Save/Analytics) và lựa chọn giấy phép mã nguồn / điều khoản sử dụng]` |

---

## 9. Quyết định thiết kế

1. **Tách `GheGame.Core` thuần C# (`noEngineReferences: true`):** Cho phép kiểm chứng 100% luật chơi bằng `dotnet test Tools/CoreTests` (~40 ms cho 27 test) độc lập khỏi Unity Editor và loại bỏ hoàn toàn sai số theo FPS thiết bị.
2. **Pre-baked Simulation kết hợp nội suy cung tròn `R = 0.5` trên `globalTau`:** Chạy `Simulation.Run` ra toàn bộ danh sách `Frame` một lần rồi mới diễn hoạt 3D, giúp dễ tua nhanh `2x`, dừng/sửa ngay không mất luồng và làm ghe ôm khít góc cua thay vì `Lerp` cắt góc bờ cát.
3. **Nâng cấp Ngã 3 tự động & gộp tổng ngân sách `Straight + Curve`:** Khác với spec ban đầu vốn gác Ngã 3 sang bản 1.0, Phase 1 cho phép người chơi kéo đâm 2 luồng để tạo Ngã 3 và tự chọn hướng nhánh chính `MergeOut` hướng về Ghe Sỉ, đồng thời gộp tổng ngân sách mảnh để không khóa cứng cách giải của người chơi.
4. **Kênh âm thanh Thủy triều tách biệt (`_tideSfxSource`) & lọc `HasTideObstacles`:** Hai file sóng sông `2.0s` ban đầu lấn át nhạc nền và kêu liên tục ở mọi màn; việc thay cặp clip `0.52s` kèm `AudioSource` riêng tự ngắt âm cũ (`Stop()`) và tắt tiếng triều ở màn `1-1..1-5` giữ cân bằng âm thanh dễ chịu.
5. **Android SAF (`ACTION_OPEN_DOCUMENT`) thay vì xin quyền Storage & bảo toàn CWD trên Windows:** Cho phép người chơi chọn nhạc trên Android 5.1–14+ không cần quyền đọc toàn bộ bộ nhớ; trên Windows sử dụng `OpenFileName.lpstrFile` dạng `IntPtr` kèm khôi phục `Environment.CurrentDirectory` trong `finally` + `Begin/EndExternalFilePicker` để Cancel Explorer không làm mất nhạc nền đang stream.
6. **Chuyển Đài Radio từ UI dựng bằng code sang 100% Prefab + Fixed Pool 8 ô:** Tách rạch ròi dữ liệu (`RadioService`) khỏi giao diện (`RadioWheelUI`), sử dụng 8 instance `RadioSlotItemView` từ `RadioSlot_Item.prefab` giúp designer chỉnh sửa trực tiếp trong Inspector không sinh GC lúc mở bánh xe, kết hợp `radio_wheel_bg` (`Read/Write Enabled`) để hit-test hình tròn không chặn thao tác vẽ luồng bên ngoài vòng tròn.
7. **Khóa pha thời gian `float speed = _FlowSpeed` trong `FloatMarketWater.shader`:** Tránh nhân `_TideLerp` vào biến pha thời gian `t` vì đạo hàm pha khi chuyển Nước Lớn ↔ Nước Ròng khiến các vân sóng trên sông bị giật trượt bất thường.
8. **Giữ nhánh fallback `Handheld.Vibrate()` trong `HapticFeedback.cs`:** Để trình đóng gói Android của Unity tự chèn quyền `android.permission.VIBRATE` vào manifest mà không cần duy trì file `AndroidManifest.xml` thủ công, trong khi máy thật có `Vibrator` trả về sớm qua nhánh `VibrationEffect` êm hơn.
