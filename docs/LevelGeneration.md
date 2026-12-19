# Tài Liệu Thuật Toán Sinh & Kiểm Định Level — Float Market

Tài liệu này nằm ngoài thư mục `Assets/` để Unity không import. Nội dung giải thích dễ hiểu toàn bộ pipeline sinh, kiểm định và lưu màn chơi trong **Float Market Tool** (`Float Market → Float Market Tool`), kèm mã nguồn tại `Assets/_Game/Editor/LevelGen/Core/`.

---

## 1. Tổng quan pipeline

```text
ChapterConfig (seed gốc, lưới, cơ chế, ngưỡng, trọng số)
        │
        ▼
[1. SINH]  Random Self-Avoiding Walk (4.1)  ──►  Simulated Annealing (4.2)
        │
        ▼
[2. VALIDATE]  (giới hạn timeout mỗi màn, mặc định 2000 ms)
        ├── A* (4.3) với heuristic 0-1 BFS chấp nhận được
        ├── Branch & Bound DFS (4.4) đếm tối đa k lời giải + số trạng thái duyệt
        ├── Greedy Baseline (4.5) (greedy_straight, greedy_hv, greedy_vh)
        ├── Ablation Test (4.6) kiểm tra mảnh thừa & cơ chế mới bắt buộc
        └── Điểm độ khó (4.7) & Ngưỡng đạt (4.8)
        │
        ▼
[3. LƯU]  Chỉ ghi màn ĐẠT vào Assets/_Game/Resources/Levels/*.json
          (hộp thoại xác nhận + backup tự động tại Backups/Levels_<timestamp>/)
```

---

## 2. Chi tiết từng thuật toán

### 4.1 Random Self-Avoiding Walk với quay lui (Randomized DFS)

- **Tên tiếng Anh:** Randomized Self-Avoiding Walk (SAW) with Backtracking.
- **File code:** `Assets/_Game/Editor/LevelGen/Core/RandomSawPathGenerator.cs`.
- **Ý tưởng:** Bắt đầu từ ô xuất phát của ghe, mỗi bước chọn ngẫu nhiên một ô kề chưa từng đi qua để tạo đường không tự cắt. Nếu đi vào ngõ cụt, thuật toán **quay lui** về ô trước và thử hướng khác. Dừng khi chạm ô đích với độ dài nằm trong khoảng `[minLength, maxLength]`.
- **Các bước:**
  1. Đánh dấu `start` đã thăm, thêm vào `path`.
  2. Nếu `current == goal`: nhận đường nếu `minLength <= path.Count <= maxLength`.
  3. Cắt nhánh nếu khoảng cách Manhattan tới `goal` lớn hơn số bước còn lại.
  4. Lọc các hướng hợp lệ trong biên nước (`1..W-2, 1..H-2`), ưu tiên rẽ hay đi thẳng theo `sawTurnProbability`, trộn ngẫu nhiên bằng `System.Random(seed)`.
  5. Gọi đệ quy; nếu thất bại thì xóa ô cuối khỏi `path` (quay lui) và tăng biến đếm `backtracks`.
- **Tham số trong `ChapterConfig`:** `sawMinLength`, `sawMaxLength`, `sawTurnProbability` (`0.35`), `sawMaxBacktracks` (`120`).
- **Ví dụ trên lưới `4×4` (chỉ phần nước trong lòng lưới, `S` = start, `G` = goal):**
  ```text
  S → . .      Bước 1: đi E sang (1,0)
  . ↓ . .      Bước 2: rẽ S xuống (1,1)
  . → → .      Bước 3-4: đi E sang (2,1), (3,1)
  . . . G      Bước 5: đi S xuống (3,2) = G  (dài 6 ô, không tự cắt)
  ```
- **Độ phức tạp:** Thời gian xấu nhất theo hàm mũ `O(3^L)` nhưng thực tế rất nhanh nhờ cắt nhánh khoảng cách Manhattan và trần `sawMaxBacktracks`. Bộ nhớ `O(L)` với `L` là độ dài đường.
- **Ưu / Nhược điểm:** Dễ cài, đảm bảo không tự cắt, tái tạo bằng seed; nhược điểm là có thể bị kẹt nếu đặt quá nhiều vật cản nên có nhánh fallback Manhattan.
- **Lý do chọn:** Tạo các đường xuất phát đa dạng, không thẳng tuột và dễ đảo thứ tự ghe trên lưới mở kiểu *Railbound*.

---

### 4.2 Simulated Annealing (Ủ mô phỏng)

- **Tên tiếng Anh:** Simulated Annealing (SA) with Metropolis Acceptance Criterion.
- **File code:** `Assets/_Game/Editor/LevelGen/Core/SimulatedAnnealingLevelGenerator.cs`.
- **Ý tưởng:** Mô phỏng quá trình nung nóng rồi làm nguội kim loại. Lúc nhiệt độ `T` cao, thuật toán dám chấp nhận vài bước làm xấu điểm số để thoát khỏi cực trị địa phương; khi `T` nguội dần, thuật toán tập trung tinh chỉnh về bố cục khó nhất và sạch nhất.
- **Trạng thái & Lân cận:** Một `CandidateBlueprint` (vị trí xuất phát ghe + vị trí các cơ chế/mảnh cố định + budget). Lân cận được sinh bằng cách dời 1 ghe `±1`, dời 1 mảnh rời `±1`, hoặc chỉnh budget `±1`.
- **Hàm năng lượng:** `E = -độ khó + tổng phạt nặng` (vi phạm không giải được, greedy thắng, có mảnh thừa, thiếu cơ chế intro, sai khoảng độ khó).
- **Quy tắc Metropolis:**
  - Nếu `ΔE = E_mới - E_cũ <= 0`: luôn nhận.
  - Nếu `ΔE > 0`: nhận với xác suất `exp(-ΔE / T)`.
  - Mỗi bước giảm nhiệt độ: `T = T × saCoolingRate` (`0.995`).
- **Dừng:** Khi tìm thấy màn đạt đủ tiêu chí hoặc hết `saRestarts × saMaxSteps`.
- **Tham số trong `ChapterConfig`:** `saInitialTemp` (`12`), `saCoolingRate` (`0.995`), `saMaxSteps` (`70`), `saRestarts` (`3`).
- **Ví dụ trên lưới `3×3` (tìm vị trí mảnh ràng buộc `|`):**
  ```text
  Trạng thái cũ (dễ, Greedy qua được):   Sau SA (dời '|' vào (1,1)):
  S . .                                    S . .
  . . |   E = +180 (phạt Greedy thắng)     . | .   E = -12.4 (chặn thẳng, đạt)
  . . G                                    . . G
  ```
- **Độ phức tạp:** Thời gian `O(saRestarts × saMaxSteps × T_eval)`. Bộ nhớ `O(W × H)` (chỉ giữ trạng thái hiện tại và tốt nhất).
- **Ưu / Nhược điểm:** Tối ưu tốt trên không gian rời rạc nhiều cực trị cục bộ, dễ tích hợp hàm phạt; nhược điểm là cần nhiều vòng đánh giá nếu board lớn (nên dùng timeout ngắn trong vòng SA và validate đầy đủ ở bước cuối).
- **Lý do chọn:** Phù hợp nhất để cân bằng cùng lúc nhiều mục tiêu trái chiều (càng ít mảnh thừa càng tốt, chặn được Greedy, giữ số lời giải nhỏ, độ khó tăng đều).

---

### 4.3 A* Search (Tìm lời giải ngắn nhất)

- **Tên tiếng Anh:** A* Search Algorithm with Admissible 0-1 BFS Heuristic.
- **File code:** `Assets/_Game/Editor/LevelGen/Core/LevelSolverAStar.cs`.
- **Ý tưởng:** Luôn ưu tiên mở trạng thái có tổng `f = g + h` nhỏ nhất, trong đó `g` là số ô người chơi đã vẽ và `h` là ước lượng **không bao giờ vượt quá** số ô tối thiểu còn phải vẽ để mọi ghe tới bến.
- **Trạng thái (state):** `(vị trí, hướng, wait, docked, inTunnel)` của tất cả ghe + bitmask bèo đã dọn + bitmask cổng mở/đóng + tập mảnh đã vẽ + tập Neo đã đặt.
- **Heuristic 0-1 BFS chấp nhận được (admissible):** Thay vì dùng khoảng cách Manhattan (sẽ **sai/không chấp nhận được** khi có Cống chui tắt đường hoặc Dòng xiết), thuật toán chạy **0-1 BFS** ngược từ slot bến của từng ghe:
  - Chi phí `0` khi bước qua ô cố định (gồm cả `Current`, `Gate` nới lỏng mở sẵn, cặp `Culvert` nhảy qua cửa đối diện) và ô đã vẽ.
  - Chi phí `1` chỉ khi bước qua ô trống `.` chưa vẽ.
  - Lấy `max` qua các ghe chưa cập bến → đảm bảo `h <= h*` kể cả khi các ghe dùng chung luồng.
- **Ví dụ trên lưới `3×3` có Cống `O` nối `(0,1)` ↔ `(2,1)`:**
  ```text
  S O(0,1) .      Manhattan từ S tới G = 4 ô (ĐÁNH GIÁ QUÁ CAO nếu qua cống!)
  . .      .      0-1 BFS: S→O(0)→O(0)→G = 0..1 ô (luôn <= chi phí thực, hợp lệ!)
  . O(2,1) G
  ```
- **Độ phức tạp:** Thời gian xấu nhất `O(b^d)` (cắt mạnh nhờ heuristic chặt & bảng `visited` + giới hạn `timeoutMs`). Bộ nhớ `O(b^d)` cho heap và `visited`.
- **Ưu / Nhược điểm:** Đảm bảo tìm ra lời giải **ngắn nhất thực sự** theo đúng luật `Simulation.cs`; nhược điểm là tốn bộ nhớ hơn DFS nếu không gian trạng thái phình to.
- **Lý do chọn:** Cần độ dài ngắn nhất **chính xác tuyệt đối** để làm budget khít và làm chuẩn cho Ablation Test.

---

### 4.4 DFS có quay lui và cắt nhánh (Branch and Bound)

- **Tên tiếng Anh:** Depth-First Search with Backtracking and Branch-and-Bound Pruning.
- **File code:** `Assets/_Game/Editor/LevelGen/Core/BranchAndBoundCounter.cs`.
- **Ý tưởng:** Duyệt sâu từng nhánh di chuyển/đặt mảnh, ngay khi thấy `số ô đã vẽ + h > shortestBudget` (không thể tốt bằng lời giải ngắn nhất) hoặc phạm luật (`AgainstCurrent`, `HitClosedGate`, `Collision`, `WrongOrder`) thì cắt ngay cả nhánh đó.
- **Mục tiêu kép:**
  1. Đếm số lời giải khác nhau tối đa tới `k` (`maxSolutionCount = 10`).
  2. Đếm số trạng thái đã duyệt **trước khi gặp lời giải đầu tiên** (`statesExplored`) — thước đo "phải suy nghĩ bao nhiêu nhánh sai".
- **Ví dụ trên lưới `3×3` (`shortestBudget = 2`):**
  ```text
  Thử nhánh đi xuống (1,0) -> (2,0) -> (2,1): g=2, h=1 -> g+h=3 > 2 => CẮT NHÁNH!
  Quay lui thử nhánh qua (1,1): g=2, h=0 -> tới G => ghi nhận lời giải #1.
  ```
- **Độ phức tạp:** Thời gian xấu nhất `O(b^d)` nhưng thực tế được khống chế chặt bởi cận dưới `g + h <= shortestBudget` và trần `k = 10`. Bộ nhớ chỉ `O(d)` cho ngăn xếp đệ quy (cộng bảng khử trùng lặp).
- **Ưu / Nhược điểm:** Tốn ít bộ nhớ, đếm chính xác nhiều lời giải và đo được số nhánh sai; nhược điểm là có thể chậm nếu trần `k` quá lớn (giới hạn bằng `timeoutMs`).
- **Lý do chọn:** Là cách trực tiếp và trung thực nhất để chứng minh màn có ít lời giải (khó đoán mò) và buộc người chơi thử/loại bỏ nhiều nhánh sai.

---

### 4.5 Greedy Baseline (Chiến lược tham lam)

- **Tên tiếng Anh:** Non-backtracking Greedy Heuristic Baseline.
- **File code:** `Assets/_Game/Editor/LevelGen/Core/GreedyBaselineChecker.cs`.
- **Ý tưởng:** Thử 3 bot đơn giản không bao giờ quay lui (`greedy_straight` ưu tiên đi thẳng, `greedy_hv` ưu tiên ngang trước dọc, `greedy_vh` ưu tiên dọc trước ngang). Nếu **bất kỳ bot nào** về đích được → màn quá dễ hoặc đường đã dẫn sẵn → **Validate thất bại**.
- **Ví dụ trên lưới `3×3`:**
  ```text
  S - -      Bot greedy_hv đi thẳng E→E→S→S chạm G => THẤT BẠI (quá dễ).
  . . .      Thêm ràng buộc '|' ở (1,1) lệch trục => cả 3 bot mắc kẹt => ĐẠT.
  . . G
  ```
- **Độ phức tạp:** Thời gian `O(3 × N_boats × W × H)`. Bộ nhớ `O(W × H)`.
- **Ưu / Nhược điểm:** Cực nhanh (`< 1 ms`), dễ hiểu; chỉ phát hiện được các màn dễ tuyến tính nên luôn đi kèm Branch & Bound và Ablation.
- **Lý do chọn:** Bộ lọc tức thì chặn mọi màn "chỉ cần nối thẳng là thắng".

---

### 4.6 Ablation Test (Thử bỏ đi)

- **Tên tiếng Anh:** Leave-One-Out Ablation Testing.
- **File code:** `Assets/_Game/Editor/LevelGen/Core/AblationTester.cs`.
- **Ý tưởng:** Lần lượt **bỏ đi** từng mảnh cố định, từng cặp Cống, từng kênh Chuông, từng Mỏ Neo rồi chạy lại A* với cùng ngân sách `shortestLen`.
  - **Kiểm tra mảnh thừa:** Nếu bỏ đi mà vẫn giải được với độ dài `<= shortestLen` → mảnh đó thừa → đánh rớt màn và đề xuất `"Xóa hoặc dời <loại>@(x,y)"`.
  - **Kiểm tra cơ chế mới (intro):** Giải lại trong khi cấm hẳn cơ chế đó; nếu vẫn giải được với độ dài `<= shortestLen` → cơ chế bị đi vòng → đánh rớt màn.
- **Ví dụ trên lưới `4×4` (`shortestLen = 4`):**
  ```text
  Bèo h(2,0) đặt lệch khỏi đường chính S→(1,2)→G:
  Bỏ h(2,0) -> vẫn giải trong 4 ô => BÁO THỪA: "Xóa hoặc dời Hyacinth@(2,0)".
  ```
- **Độ phức tạp:** Thời gian `O(M × T_A*)` với `M` là số mảnh/cơ chế nội lưới (bị chặn bởi phần `timeoutMs` còn lại). Bộ nhớ bằng một lần chạy A*.
- **Ưu / Nhược điểm:** Chắc chắn toán học rằng không có vật cản trang trí vô nghĩa; nhược điểm là tốn thời gian giải lặp lại khi màn nhiều cơ chế (đã đặt trần riêng mỗi phép thử).
- **Lý do chọn:** Bảo đảm mọi cơ chế người chơi nhìn thấy đều phục vụ trực tiếp câu đố.

---

### 4.7 Điểm độ khó có trọng số

- **Công thức (`DifficultyScorer.cs`):**
  ```text
  độ khó = w1 × độ dài lời giải ngắn nhất
         + w2 × số cơ chế đồng thời
         + w3 × ln(số trạng thái duyệt)
         − w4 × số lời giải đếm được
  ```
- **Hệ số mặc định trong `ChapterConfig`:** `w1 = 1.5`, `w2 = 3.0`, `w3 = 2.0`, `w4 = 0.5`.
- **Ý nghĩa:** Lời giải dài hơn, phối hợp nhiều cơ chế hơn và đòi hỏi duyệt nhiều nhánh sai hơn sẽ tăng điểm; có nhiều cách giải khác nhau làm giảm điểm.

---

## 3. Bảng thuật ngữ

| Thuật ngữ | Giải thích ngắn |
| :--- | :--- |
| **State** | Ảnh chụp đầy đủ của bàn chơi tại 1 tick: vị trí/hướng/trạng thái từng ghe, bèo đã dọn, cổng mở/đóng, mảnh và Neo đã đặt. |
| **Heuristic** | Hàm ước lượng nhanh số bước/ô còn lại từ state hiện tại tới đích để dẫn đường thuật toán tìm kiếm. |
| **Admissible** | Tính chất "chấp nhận được" của heuristic: luôn ước lượng `<=` chi phí tối ưu thực tế (`h <= h*`), bảo đảm A* tìm đúng đáp án ngắn nhất. |
| **Backtracking** | Kỹ thuật quay lui về quyết định trước đó khi đi vào ngõ cụt hoặc vi phạm luật để thử nhánh khác. |
| **Branch and Bound** | Duyệt nhánh kết hợp cắt bỏ sớm các nhánh có cận dưới `g + h` vượt quá giới hạn tốt nhất hiện có. |
| **Nhiệt độ Annealing (`T`)** | Tham số điều khiển mức độ "liều" trong Simulated Annealing: `T` cao dễ nhận bước xấu để thoát bẫy cục bộ, `T` giảm dần để hội tụ. |
| **Ablation** | Phép kiểm định loại bỏ từng thành phần đơn lẻ (mảnh, cơ chế, Neo) để xem kết quả có suy giảm/vỡ hay không. |

---

## 4. Hướng dẫn dùng Float Market Tool & định dạng Level

- **Mở công cụ:** Menu duy nhất **`Float Market → Float Market Tool`** → chọn nhóm **`Level`** ở thanh bên trái.
- **Thao tác chính:**
  1. Chọn `ChapterConfig` (Ch.1 hoặc Ch.2), chỉnh seed gốc (hoặc bấm `Random`) và tham số nếu cần → bấm **`Lưu cấu hình`**.
  2. Bấm **`Generate chương`** để sinh bằng thuật toán 4.1 + 4.2 + validate 4.3–4.8 (không đơ Unity nhờ `EditorApplication.update`, có thanh tiến trình và nút **`Hủy`**). Hoặc bấm **`Nạp JSON & Validate`** để kiểm tra các file đang chạy.
  3. Trên từng dòng màn: bấm **`Sinh lại`** (tăng `seedSalt`), **`Validate`**, và xem **preview lưới** (bật/tắt overlay lời giải).
  4. Bấm **`Lưu màn Đạt`**: hộp thoại xác nhận, tự động sao lưu file cũ vào `Backups/Levels_<timestamp>/`, **chỉ ghi đè các màn đạt tiêu chí**.
- **Định dạng file JSON (`Assets/_Game/Resources/Levels/w<ch>-<mm>.json`):** `id`, `name`, `mechanics`, `grid` (ASCII), `boats`, `dock` (`mother` + `slots`), `merges`, `bells`, `gates`, `culverts`, `budget`, `maxTicks`, `solution` (`pieces` + `anchors`). Đọc bởi `LevelIO.cs`.

---

## 5. Tài liệu tham khảo (tên chuẩn để tìm hiểu thêm)

- *Self-Avoiding Walk (SAW)* / *Randomized Depth-First Search Maze Generation*
- *Simulated Annealing* — Kirkpatrick, Gelatt & Vecchi (1983), *Metropolis-Hastings Acceptance Criterion*
- *A\* Search Algorithm* — Hart, Nilsson & Raphael (1968), *0-1 Breadth-First Search*
- *Branch and Bound* — Land & Doig (1960)
- *Greedy Best-First Baseline*
- *Ablation Study* (in procedural content generation & machine learning evaluation)
