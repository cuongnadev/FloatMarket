# CREDITS & AUDIO LICENSES — FLOAT MARKET

Toàn bộ âm thanh trong *Float Market* được tuyển chọn từ các nguồn **Creative Commons (CC0 1.0 Public Domain & CC BY 4.0)** hợp lệ cho phát hành game thương mại, hoàn toàn không dùng nhạc bản quyền thương mại.

---

## 1. Nhạc nền mặc định (`Assets/Audio/Music/` — `Streaming`)

| Đích trong dự án | Tên bài gốc | Tác giả | Link trực tiếp đã kiểm chứng | Định dạng & Thời lượng | Giấy phép | Yêu cầu ghi công |
| :--- | :--- | :--- | :--- | :---: | :---: | :--- |
| `bgm_mekong_morning.mp3` | **Senbazuru** | Kevin MacLeod (`incompetech.com`) | https://incompetech.com/music/royalty-free/mp3-royaltyfree/Senbazuru.mp3 | MP3 · `1:34` | **CC BY 4.0** | **Có** (ghi ở màn About / Credits dưới đây) |
| `bgm_river_breeze.mp3` | **Eastern Thought** | Kevin MacLeod (`incompetech.com`) | https://incompetech.com/music/royalty-free/mp3-royaltyfree/Eastern%20Thought.mp3 | MP3 · `4:22` | **CC BY 4.0** | **Có** (ghi ở màn About / Credits dưới đây) |
| `bgm_sunny_market.mp3` | **Carefree** | Kevin MacLeod (`incompetech.com`) | https://incompetech.com/music/royalty-free/mp3-royaltyfree/Carefree.mp3 | MP3 · `3:25` | **CC BY 4.0** | **Có** (ghi ở màn About / Credits dưới đây) |
| `bgm_sunset_chill.mp3` | **Bossa Antigua** | Kevin MacLeod (`incompetech.com`) | https://incompetech.com/music/royalty-free/mp3-royaltyfree/Bossa%20Antigua.mp3 | MP3 · `4:43` | **CC BY 4.0** | **Có** (ghi ở màn About / Credits dưới đây) |

*(Tùy chọn mở rộng nếu muốn thêm bản sáo sông nước: **River Flute** — Kevin MacLeod, `20:28`, `CC BY 4.0`, nguồn `incompetech.com`.)*

### Văn bản ghi công chuẩn (Incompetech CC BY 4.0):
```text
"Senbazuru", "Eastern Thought", "Carefree", "Bossa Antigua"
Kevin MacLeod (incompetech.com)
Licensed under Creative Commons: By Attribution 4.0 License
http://creativecommons.org/licenses/by/4.0/
```

---

## 2. Hiệu ứng âm thanh ngắn (`Assets/Audio/SFX/` — `Preload`)

| Đích trong dự án | Mục đích trong game | File / Bài gốc gợi ý | Tác giả | Link trực tiếp đã kiểm chứng | Định dạng & Thời lượng | Giấy phép | Yêu cầu ghi công |
| :--- | :--- | :--- | :--- | :--- | :---: | :---: | :--- |
| `sfx_click.ogg` | Bấm mọi nút UI (`PlayButtonClick`) | `click_002.ogg` (*Interface Sounds*) | Kenney (`kenney.nl`) | https://kenney.nl/assets/interface-sounds | OGG · `< 0.2s` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_place.wav` | Đặt / xoay mảnh luồng (`PlayPlaceTrack`) | **Water Drop Sound.wav** (ID `165206`) | `metaepitome` (Freesound) | https://freesound.org/people/metaepitome/sounds/165206/ | WAV · `0:00.251` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_erase.ogg` | Xóa luồng / nhấc Mỏ Neo (`PlayEraseTrack`) | `drop_002.ogg` (*Interface Sounds*) | Kenney (`kenney.nl`) | https://kenney.nl/assets/interface-sounds | OGG · `< 0.3s` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_empty.ogg` | Hết ngân sách mảnh/Neo (`PlayBudgetEmpty`) | `error_004.ogg` (*Interface Sounds*) | Kenney (`kenney.nl`) | https://kenney.nl/assets/interface-sounds | OGG · `< 0.4s` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_anchor.wav` | Thả Mỏ Neo xuống sông (`PlayDropAnchor`) | **Big Water Splash** (ID `442773`) | `qubodup` (Freesound) | https://freesound.org/s/442773/ | WAV · `0:02.172` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_dock.ogg` | Ghe cập khớp ô bến ghép (`PlayDockSuccess`) | `confirmation_002.ogg` (*Interface Sounds*) | Kenney (`kenney.nl`) | https://kenney.nl/assets/interface-sounds | OGG · `< 0.5s` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_victory.wav` | Thắng màn chơi (`PlayVictory`) | **Game SFX - Victory Sound** (ID `776041`) | `hushless` (Freesound) | https://freesound.org/s/776041/ | WAV · `~0:03.45` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_fail.wav` | Mắc cạn / đụng cầu / va chạm (`PlayFail`) | **Wrong Answer Buzzer** (ID `650842`) | `-Andreas` (Freesound) | https://freesound.org/s/650842/ | WAV · `~0:00.27` | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_cloud.wav` *(hoặc `.ogg`)* | Mây chuyển Scene / màn chơi (`PlayCloudWhoosh`) | **swoosh.wav** (ID `575836`) *(hoặc `open_003.ogg` từ Kenney Interface Sounds đã tải)* | `Garysguff` (Freesound) / Kenney | https://freesound.org/people/Garysguff/sounds/575836/ *(hoặc https://kenney.nl/assets/interface-sounds)* | WAV · `~0:04.4` *(hoặc OGG `<0.5s`)* | **CC0 1.0 Universal** | Không bắt buộc |
| `sfx_current.wav` | Dòng chảy xiết (`Current`) | Procedural (sinh bởi `Tools/mechanics_gen/`) | Dự án Float Market | Nội bộ | WAV | Dự án nội bộ | Không |
| `sfx_hyacinth.wav` | Dọn bãi bèo lục bình (`Hyacinth`) | Procedural (sinh bởi `Tools/mechanics_gen/`) | Dự án Float Market | Nội bộ | WAV | Dự án nội bộ | Không |
| `sfx_bell.wav` | Chạm phao chuông (`Bell`) | Procedural (sinh bởi `Tools/mechanics_gen/`) | Dự án Float Market | Nội bộ | WAV | Dự án nội bộ | Không |
| `sfx_gate.wav` | Đóng/mở cổng hai cánh (`Gate`) | Procedural (sinh bởi `Tools/mechanics_gen/`) | Dự án Float Market | Nội bộ | WAV | Dự án nội bộ | Không |
| `sfx_culvert.wav` | Chui qua cống (`Culvert`) | Procedural (sinh bởi `Tools/mechanics_gen/`) | Dự án Float Market | Nội bộ | WAV | Dự án nội bộ | Không |
| `sfx_coin.wav` | Nhận xu (Daily Rewards, thắng màn, mua Shop) | Kenney RPG/Casino Audio / tương đương | Kenney | https://kenney.nl/assets/ | WAV/OGG | **CC0 1.0 Universal** | Không bắt buộc |

---

## 3. Quy trình tích hợp nhanh trong Unity

1. Tải các file theo link trực tiếp trong bảng trên (hoặc giải nén gói `Interface Sounds` của Kenney).
2. Đổi tên theo đúng cột **Đích trong dự án** và copy vào `Assets/Audio/Music/` và `Assets/Audio/SFX/`.
3. Quay lại cửa sổ Unity Editor:
   - `AudioAssetSetupEditor` tự động chạy cấu hình Import (`Streaming` cho Music, `Mono + Preload` cho SFX) và tự gắn toàn bộ clip vào `Assets/_Game/Resources/AudioLibrary.asset`.
   - Có thể chạy thủ công từ cửa sổ: **`Float Market → Float Market Tool → Audio → Sync Audio Library`**.
