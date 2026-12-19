HUONG DAN DAT FILE HIEU UNG AM THANH (Assets/Audio/SFX)
============================================================

Dat 15 file SFX (.ogg hoac .wav) vao dung thu muc nay theo dung ten file ben duoi:

1.  sfx_click      -> Click nut UI (goi y Kenney Interface Sounds: click_002.ogg)
2.  sfx_place      -> Dat / xoay manh luong nuoc (goi y Freesound ID 165206: Water Drop Sound.wav)
3.  sfx_erase      -> Xoa luong / nhac Neo (goi y Kenney Interface Sounds: drop_002.ogg)
4.  sfx_empty      -> Het ngan sach manh / Neo (goi y Kenney Interface Sounds: error_004.ogg)
5.  sfx_anchor     -> Tha Mo Neo xuong song (goi y Freesound ID 442773: Big Water Splash.wav)
6.  sfx_dock       -> Ghe ghep khop o ben (goi y Kenney Interface Sounds: confirmation_002.ogg)
7.  sfx_victory    -> Thang man choi (goi y Freesound ID 776041: Game SFX - Victory Sound.wav hoac Kenney jingles_PIZZI10.ogg)
8.  sfx_fail       -> Ghe mac can / va cham / cong dong (goi y Freesound ID 650842: Wrong Answer Buzzer.wav)
9.  sfx_cloud      -> May chuyen Scene / chuyen man (Freesound ID 575836: swoosh.wav [CC0], hoac open_003.ogg)
10. sfx_current    -> Dong chay xiet (procedural tu Tools/mechanics_gen/)
11. sfx_hyacinth   -> Don bai beo luc binh (procedural tu Tools/mechanics_gen/)
12. sfx_bell       -> Cham phao chuong (procedural tu Tools/mechanics_gen/)
13. sfx_gate       -> Dong/mo cong 2 canh (procedural tu Tools/mechanics_gen/)
14. sfx_culvert    -> Chui qua cong (procedural tu Tools/mechanics_gen/)
15. sfx_coin       -> Nhan xu (Daily Rewards, thang man, mua Shop - Kenney RPG/Casino Audio, CC0)

Xem day du link tai truc tiep, tac gia va giay phep trong file CREDITS.md o thu muc goc du an!
Khi copy vao thu muc nay trong Unity:
- AudioAssetSetupEditor tu dong cau hinh Force To Mono = True, Vorbis 75%, Preload Audio Data = On (DecompressOnLoad cho clip ngan, CompressedInMemory cho stinger dai >1.5s) va gan tu dong vao Assets/_Game/Resources/AudioLibrary.asset.
