using System;
using System.Collections.Generic;
using GheGame.Core;
using TMPro;
using UnityEngine;

namespace GheGame.Game.Localization
{
  public enum GameLanguage
  {
    Vi = 0,
    En = 1
  }

  /// <summary>
  /// Central localization utility (Vietnamese / English):
  /// - All localized strings live in ViTable &amp; EnTable.
  /// - Provides Get, Format, Apply(TMP_Text), GetLevelHint, and GetFailReason.
  /// - Persists selected language in PlayerPrefs and fires OnLanguageChanged on switch.
  /// </summary>
  public static class LocalizationUtils
  {
    private const string PrefKeyLang = "FloatMarket_Language";
    private const string HintKeyPrefix = "hint.";

    public static event Action OnLanguageChanged;

    private static readonly Dictionary<string, string> ViTable = new Dictionary<string, string>
    {
      // Main Menu & Level Select
      [LocKey.MenuPlay] = "CHƠI NGAY",
      [LocKey.MenuLevels] = "CHỌN MÀN",
      [LocKey.LevelsTitle] = "CHỌN MÀN CHƠI",
      [LocKey.LevelsLocked] = "KHÓA",
      [LocKey.CommonClose] = "Đóng",
      [LocKey.CommonCloseUpper] = "ĐÓNG",

      // Settings
      [LocKey.SettingsTitle] = "CÀI ĐẶT",
      [LocKey.SettingsMusic] = "Nhạc nền",
      [LocKey.SettingsSfx] = "Hiệu ứng",
      [LocKey.SettingsLanguage] = "Ngôn ngữ",
      [LocKey.SettingsLanguageValue] = "Tiếng Việt",
      [LocKey.SettingsReset] = "Xóa tiến trình",
      [LocKey.SettingsResetConfirm] = "Chắc chắn xóa?",
      [LocKey.SettingsResetDone] = "Đã về 1-1!",

      // HUD & Tides
      [LocKey.BoardGoalBadge] = "ĐÍCH",
      [LocKey.HudHintFree] = "FREE",
      [LocKey.HudTideHigh] = "Nước Lớn ({0})",
      [LocKey.HudTideLow] = "Nước Ròng ({0})",
      [LocKey.HudWinDelivery] = "Hoàn thành chuyến hàng!",
      [LocKey.HudWinChapterToast] = "Chúc mừng! Bạn đã hoàn thành Chương 1!",

      // Interactive Tutorial
      [LocKey.TutorialSkip] = "Bỏ qua hướng dẫn",
      [LocKey.TutorialSkipShort] = "Bỏ qua",
      [LocKey.TutorialStepCounter] = "Bước {0}/{1}",
      [LocKey.TutorialHeaderLabel] = "Hướng dẫn",
      [LocKey.TutorialNext] = "Tiếp",
      [LocKey.TutorialReplay] = "Xem lại mẫu",
      [LocKey.TutorialSkipConfirmTitle] = "Bỏ qua hướng dẫn?",
      [LocKey.TutorialSkipConfirmYes] = "Bỏ qua",
      [LocKey.TutorialSkipConfirmNo] = "Tiếp tục",

      [LocKey.TutBasicDraw] = "Chạm giữ ghe 1 rồi kéo để vẽ luồng.",
      [LocKey.TutBasicRetract] = "Kéo ngược dọc đường để rút bớt.",
      [LocKey.TutBasicConnect] = "Nối luồng tới bến ĐÍCH.",
      [LocKey.TutBasicPlay] = "Bấm Play để thuyền chạy.",
      [LocKey.TutMultiAction] = "Nối ghe theo thứ tự 1 → 2 → 3 tới ĐÍCH.",
      [LocKey.TutMergeAction] = "Kéo luồng ghe 2 chạm luồng 1 để gộp.",
      [LocKey.TutTideShoal1] = "Thanh thủy triều báo nhịp Nước Lớn và Nước Ròng.",
      [LocKey.TutTideShoal2] = "Bãi nông chỉ qua được lúc Nước Lớn. Hãy canh nhịp!",
      [LocKey.TutTideBridge1] = "Gầm cầu chỉ chui được lúc Nước Ròng.",
      [LocKey.TutAnchor1] = "Nối luồng thẳng qua bãi nông trước khi thả Neo.",
      [LocKey.TutAnchor2] = "Bấm nút Mỏ Neo để chọn công cụ thả Neo.",
      [LocKey.TutAnchor3] = "Chạm luồng thẳng để thả Neo đợi 2 nhịp.",
      [LocKey.TutFixedMerge1] = "Ngã 3 cố định đã chốt hướng ra.",
      [LocKey.TutAsymTide1] = "Chu kỳ nước đổi nhịp. Hãy nhìn số nhịp!",

      [LocKey.TutBasic1] = "Đây là ghe 1. Ghe cần tới ĐÍCH.",
      [LocKey.TutBasic2] = "Xem mẫu: chạm giữ ghe 1 rồi kéo để vẽ luồng.",
      [LocKey.TutBasic3] = "Thử chạm giữ ghe 1 và kéo để vẽ luồng.",
      [LocKey.TutBasic4] = "Xem mẫu: kéo ngược dọc đường để rút bớt.",
      [LocKey.TutBasic5] = "Thử kéo ngược để rút đoạn vừa vẽ.",
      [LocKey.TutBasic6] = "Đường phải nối tới ĐÍCH.",
      [LocKey.TutBasic7] = "Vẽ luồng từ ghe 1 tới ĐÍCH.",
      [LocKey.TutBasic8] = "Bấm Play để thuyền chạy.",
      [LocKey.TutMulti1] = "Nối theo thứ tự 1 → 2 → 3 tới ĐÍCH.",
      [LocKey.TutMulti2] = "Thử nối 1 → 2 → 3 tới ĐÍCH.",
      [LocKey.TutMerge1] = "Luồng 2 chạm vào luồng 1 sẽ gộp lại.",
      [LocKey.TutMerge2] = "Thử chạm giữ ghe 2, kéo chạm vào luồng 1 để gộp.",

      // Chapter Victory
      [LocKey.VictoryRibbon] = "CHIẾN THẮNG!",
      [LocKey.VictoryBody] = "Bạn đã hoàn thành trọn vẹn {0}/{0} màn\nChương 1: Chợ Nổi Miền Tây!",
      [LocKey.VictoryReplay] = "Chơi lại",
      [LocKey.VictoryMenu] = "Về Menu",

      // Hint Booster
      [LocKey.HintAlreadyDone] = "Bạn đã xếp đúng đường dẫn gợi ý rồi — bấm nút Chạy ngay nhé!",
      [LocKey.HintOutOfBoosters] = "{0} (Hết Booster đường dẫn — qua màn mới để nhận thêm!)",
      [LocKey.HintTapMore] = "{0} (Bấm thêm để mở tiếp đường dẫn!)",
      [LocKey.HintDefault] = "Gợi ý: Nối các ghe về bến Ghe Sỉ theo đúng thứ tự 1 → 2 → 3!",

      // 18 Chapter 1 Level Hints
      [LocKey.HintW101] = "Gợi ý: Kéo nối thẳng luồng từ ghe đến bến Ghe Sỉ!",
      [LocKey.HintW102] = "Gợi ý: Kéo luồng lượn chữ S vòng qua hai cù lao dừa!",
      [LocKey.HintW103] = "Gợi ý: Kéo nhánh Ghe 2 đâm lên nhập vào luồng Ghe 1 để tạo Ngã 3!",
      [LocKey.HintW104] = "Gợi ý: Ghe Đỏ (1) từ trên đi thẳng qua; hãy cho Ghe Vàng (2) vòng xuống phía dưới để nối đuôi!",
      [LocKey.HintW105] = "Gợi ý: Ghe Đỏ đi thẳng, Ghe Vàng nhập từ trên, còn Ghe Xanh (3) vòng qua cù lao dưới nối đuôi cuối!",
      [LocKey.HintW106] = "Gợi ý: Bãi nông chỉ qua được lúc NƯỚC LỚN! Hãy vòng thêm 2 ô bên dưới để canh con nước.",
      [LocKey.HintW107] = "Gợi ý: Gầm cầu chỉ chui được lúc NƯỚC RÒNG! Cho Ghe 1 vòng nhẹ 2 ô rồi Ghe 2 nối đuôi qua chung nhịp Ròng.",
      [LocKey.HintW108] = "Gợi ý: Chọn chế độ Mỏ Neo và thả lên ô luồng thẳng trước bãi nông để đợi Nước Lớn!",
      [LocKey.HintW109] = "Gợi ý: Thả Mỏ Neo trước Ghe Vàng (2) để nhường Ghe Đỏ (1) nhập Ngã 3 cố định trước!",
      [LocKey.HintW110] = "Gợi ý: Ghe Đỏ (1) đi vòng vượt bãi nông dọc; Ghe Vàng (2) chui cầu Nước Ròng rồi thả Mỏ Neo nhường đường!",
      [LocKey.HintW111] = "Gợi ý: Dùng cả 2 Mỏ Neo ở hai nhánh trước khi hợp lưu để cả hai ghe vượt Bãi Nông lúc Lớn và Cầu lúc Ròng!",
      [LocKey.HintW112] = "Gợi ý: Dùng 2 Mỏ Neo cho Ghe Đỏ & Ghe Vàng, còn Ghe Xanh (3) đi vòng qua cù lao dưới đợi nhịp cầu Ròng kế tiếp!",
      [LocKey.HintW113] = "Gợi ý: Ghe Đỏ (1) từ trên đi xuống cần 1 Mỏ Neo để qua cầu Nước Ròng; Ghe Vàng (2) lội ngược sang trái rồi vòng lên nối đuôi!",
      [LocKey.HintW114] = "Gợi ý: Cả Ghe Đỏ (1) và Ghe Xanh (3) dùng CHUNG 1 Mỏ Neo! Ghe Vàng (2) vòng đường trên xen giữa vượt bãi nông.",
      [LocKey.HintW115] = "Gợi ý: Con nước lệch pha (2 Lớn / 4 Ròng)! Dùng 2 Mỏ Neo cùng vòng cua phía dưới để Ghe 2 đón nhịp Lớn thứ hai.",
      [LocKey.HintW116] = "Gợi ý: Đặt 2 Mỏ Neo cho Ghe 1 và Ghe 2; Ghe 3 vòng cua qua cù lao dưới cùng vượt cầu dọc và bãi nông nối đuôi!",
      [LocKey.HintW117] = "Gợi ý: Ghe Xanh (3) vòng qua góc cua dưới nhập trước Bãi Nông sau Ghe Đỏ (1); Ghe Vàng (2) thả Neo trên góc phải để vào giữa!",
      [LocKey.HintW118] = "Gợi ý: Con nước 3/6! Đặt đủ 3 Mỏ Neo trên 3 nhánh, cho Ghe 2 vòng trên qua cầu dọc và Ghe 3 vòng dưới về hợp lưu!",

      // Fail Reasons
      [LocKey.FailBrokenChannel] = "Đứt luồng nước!",
      [LocKey.FailWrongSide] = "Ghe đi ngược chiều bến!",
      [LocKey.FailRanAground] = "Ghe mắc cạn ở bãi nông!",
      [LocKey.FailHitBridge] = "Ghe đụng gầm cầu!",
      [LocKey.FailCollision] = "Hai ghe va chạm nhau!",
      [LocKey.FailWrongOrder] = "Sai thứ tự đơn hàng!",
      [LocKey.FailTimeout] = "Ghe đi vòng quá lâu!",
      [LocKey.FailDefault] = "Thử lại nhé!",

      // GTA-style Background Radio Wheel
      [LocKey.RadioTrack1] = "Chợ Sớm Miền Tây",
      [LocKey.RadioTrack2] = "Gió Sông Hậu",
      [LocKey.RadioTrack3] = "Chợ Nổi Rộn Ràng",
      [LocKey.RadioTrack4] = "Hoàng Hôn Trên Sông",

      [LocKey.RadioTitle] = "ĐÀI SÔNG NƯỚC",
      [LocKey.RadioAddSlot] = "Thêm nhạc",
      [LocKey.RadioEmptySlot] = "Ô trống (+)",
      [LocKey.RadioVolume] = "Âm lượng nhạc",
      [LocKey.RadioHoldHint] = "Nhấn giữ ô để quản lý",
      [LocKey.RadioPlaying] = "Đang phát",
      [LocKey.RadioPaused] = "Tạm dừng",
      [LocKey.RadioHiddenTag] = "Đang ẩn",
      [LocKey.RadioNoAudioFile] = "Chưa có file audio",
      [LocKey.RadioButtonLabel] = "RADIO",
      [LocKey.RadioDefaultTag] = "Mặc định",
      [LocKey.RadioCustomTag] = "Nhạc tự chọn",

      [LocKey.RadioActionRename] = "Đổi tên",
      [LocKey.RadioActionReplace] = "Thay bài mới",
      [LocKey.RadioActionDelete] = "Xóa bài",
      [LocKey.RadioActionHide] = "Ẩn khỏi vòng",
      [LocKey.RadioActionShow] = "Hiện lại",
      [LocKey.RadioRenameTitle] = "ĐẶT TÊN HIỂN THỊ",
      [LocKey.RadioNamePlaceholder] = "Nhập tên bài hát...",
      [LocKey.RadioSave] = "Lưu",
      [LocKey.RadioCancel] = "Hủy",
      [LocKey.RadioDeleteTitle] = "XÓA BÀI HÁT?",
      [LocKey.RadioDeleteConfirm] = "Xóa \"{0}\" khỏi vòng nhạc và xóa file đã lưu trên máy?",
      [LocKey.RadioReplaceFullTitle] = "ĐÃ ĐỦ 3 BÀI TÙY CHỈNH",
      [LocKey.RadioReplaceFullDesc] = "Chọn 1 ô nhạc bên dưới để thay thế bằng bài mới:",
      [LocKey.RadioCannotHideLast] = "Cần giữ ít nhất 1 bài hát đang hiển thị!",

      [LocKey.RadioErrUnsupportedFormat] = "Chỉ hỗ trợ định dạng .mp3, .ogg hoặc .wav!",
      [LocKey.RadioErrTooLarge] = "File vượt quá {0} MB! Vui lòng chọn file nhẹ hơn.",
      [LocKey.RadioErrInvalidAudio] = "Không đọc được file âm thanh này. Hãy thử file MP3/OGG/WAV khác.",
      [LocKey.RadioErrPickerUnavailable] = "Nền tảng hiện tại chưa hỗ trợ mở hộp chọn file.",
      [LocKey.RadioMsgAdded] = "Đã thêm & phát: {0}",
      [LocKey.RadioMsgReplaced] = "Đã thay thế bài hát: {0}",
      [LocKey.RadioMsgDeleted] = "Đã xóa \"{0}\".",
      [LocKey.RadioMsgRenamed] = "Đã đổi tên thành \"{0}\".",

      // Floating Market Coins, Shop & Daily Rewards
      [LocKey.MenuShop] = "SẠP HÀNG",
      [LocKey.MenuDaily] = "QUÀ NGÀY",
      [LocKey.CoinUnit] = "Xu",
      [LocKey.FreezeUnit] = "Bùa",
      [LocKey.HudWinCoins] = "Hoàn thành chuyến hàng! +{0} Xu",
      [LocKey.HudWinCoinsMastery] = "Hoàn thành chuyến hàng! +{0} Xu (+{1} Khéo Tay)",
      [LocKey.HudWinCoinClearTag] = "Thưởng hoàn thành màn!",
      [LocKey.HudWinCoinMasteryTag] = "+{0} Xu Khéo Tay (Không Gợi Ý)",
      [LocKey.HudWinCoinReplayTag] = "Thưởng chơi lại màn",
      [LocKey.HudWinCoinCapReached] = "Hoàn thành! (Hết 5 lượt Xu chơi lại hôm nay)",

      [LocKey.ShopTitle] = "SẠP CHỢ NỔI",
      [LocKey.ShopTabRiver] = "Dòng Sông",
      [LocKey.ShopTabBoat] = "Bộ Ghe",
      [LocKey.ShopTabProp] = "Cây Bẹo 3D",
      [LocKey.ShopTabVfx] = "Hiệu Ứng",
      [LocKey.ShopBtnEquipped] = "Đang dùng",
      [LocKey.ShopBtnEquip] = "Trang bị",
      [LocKey.ShopBtnBuy] = "Mua · {0} Xu",
      [LocKey.ShopBtnLockedPrice] = "{0} Xu",
      [LocKey.ShopBtnStackFull] = "Đã đầy {0}/{0}",
      [LocKey.ShopOwnedCount] = "Đang có: {0}/{1}",
      [LocKey.ShopPreviewing] = "Xem thử: {0}",
      [LocKey.ShopTideHighBtn] = "Nước Lớn",
      [LocKey.ShopTideLowBtn] = "Nước Ròng",
      [LocKey.ShopExclusiveDay7] = "Quà Ngày 7",
      [LocKey.ShopToastBought] = "Đã mở khóa & trang bị {0}!",
      [LocKey.ShopToastEquipped] = "Đã trang bị {0}.",
      [LocKey.ShopToastNeedCoins] = "Cần thêm {0} Xu — thắng màn mới hoặc nhận Quà Ngày!",
      [LocKey.ShopToastFreezeBought] = "Đã thêm 1 Bùa Giữ Chuỗi ({0}/{1}).",
      [LocKey.ShopToastFreezeFull] = "Túi Bùa Giữ Chuỗi đã đầy {0}/{0}!",

      // Shop Catalog Item Names & Descriptions (18 items)
      ["shop.item.river_default.name"] = "Sáng Sớm Cái Răng",
      ["shop.item.river_default.desc"] = "Làn nước xanh ngọc truyền thống buổi chợ sớm miền Tây.",
      ["shop.item.river_sunset.name"] = "Hoàng Hôn Sông Hậu",
      ["shop.item.river_sunset.desc"] = "Mặt sông tím ấm ánh nắng chiều vàng hồng rực rỡ.",
      ["shop.item.river_alluvial.name"] = "Mùa Nước Nổi Phù Sa",
      ["shop.item.river_alluvial.desc"] = "Nước phù sa nâu mật đậm đà bên bờ cỏ xanh ngát mùa nước nổi.",
      ["shop.item.river_lantern_night.name"] = "Đêm Hoa Đăng",
      ["shop.item.river_lantern_night.desc"] = "Dòng sông đêm lam thẫm phản chiếu ánh đèn hoa đăng ấm áp.",

      ["shop.item.boat_default.name"] = "Ghe Gỗ Miền Tây",
      ["shop.item.boat_default.desc"] = "Sắc ghe Đỏ - Vàng - Lam quen thuộc đậm chất thương hồ.",
      ["shop.item.boat_pastel.name"] = "Ghe Pastel Mùa Xuân",
      ["shop.item.boat_pastel.desc"] = "Bảng màu san hô, vàng kem và bạc hà dịu mắt ngày xuân.",
      ["shop.item.boat_lacquer.name"] = "Ghe Sơn Mài Hoàng Gia",
      ["shop.item.boat_lacquer.desc"] = "Thân đen sơn mài thếp vàng 24K cùng sắc Đỏ - Vàng - Lam vương giả.",
      ["shop.item.boat_lantern.name"] = "Ghe Lồng Đèn Chợ Đêm",
      ["shop.item.boat_lantern.desc"] = "Thân tím hoa đăng cùng sắc cam lửa, chanh neon và xanh điện nổi bật ban đêm.",

      ["shop.item.prop_fruit_default.name"] = "Cây Bẹo Trái Cây",
      ["shop.item.prop_fruit_default.desc"] = "Cây bẹo treo dưa hấu và khóm truyền thống trên mỗi ghe.",
      ["shop.item.prop_lotus.name"] = "Cây Bẹo Hoa Sen",
      ["shop.item.prop_lotus.desc"] = "Đóa sen hồng nở rộ trên lá xanh (tặng miễn phí Ngày 7 Tuần 1).",
      ["shop.item.prop_lantern.name"] = "Cây Bẹo Đèn Lồng Đỏ",
      ["shop.item.prop_lantern.desc"] = "Sào tre treo lồng đèn đỏ tua vàng lung linh mũi ghe.",
      ["shop.item.prop_apricot.name"] = "Cây Bẹo Hoa Mai Tết",
      ["shop.item.prop_apricot.desc"] = "Nhành mai vàng rực rỡ đón không khí Tết phương Nam.",
      ["shop.item.prop_dragon_prow.name"] = "Mũi Ghe Rồng Vàng",
      ["shop.item.prop_dragon_prow.desc"] = "Đầu rồng thếp vàng uy nghi gắn mũi Ghe Sỉ & viền ghe con.",

      ["shop.item.vfx_default.name"] = "Bọt Sóng Trắng",
      ["shop.item.vfx_default.desc"] = "Vòng sóng trắng nhẹ và sao vàng chuẩn khi cập bến.",
      ["shop.item.vfx_jade.name"] = "Sóng Ngọc Bích",
      ["shop.item.vfx_jade.desc"] = "Đuôi sóng và vòng cập bến ánh sắc ngọc bích tươi mát.",
      ["shop.item.vfx_apricot_petal.name"] = "Cánh Hoa Mai Vàng",
      ["shop.item.vfx_apricot_petal.desc"] = "Cánh mai vàng bung nở rộn ràng mỗi lúc ghe cập bến.",
      ["shop.item.vfx_firefly.name"] = "Đom Đóm Đêm Sông",
      ["shop.item.vfx_firefly.desc"] = "Những đốm sáng vàng lục lấp lánh quanh ghe và sóng nước.",
      ["shop.item.perk_streak_freeze.name"] = "Bùa Giữ Chuỗi",
      ["shop.item.perk_streak_freeze.desc"] = "Tự động cứu chuỗi & nhận bù quà ngày lỡ nếu bạn nghỉ 1 ngày (tối đa 3).",

      // Daily Rewards
      [LocKey.DailyTitle] = "CHỢ SỚM MỖI NGÀY",
      [LocKey.DailySubtitle] = "Điểm danh theo tuần lịch thực · Lặp lại mỗi tuần",
      [LocKey.DailyWeekBadge] = "Tuần {0} · Lặp lại hàng tuần",
      [LocKey.DailyDateRange] = "{0} – {1}",
      [LocKey.DailyWeekdayMon] = "T2",
      [LocKey.DailyWeekdayTue] = "T3",
      [LocKey.DailyWeekdayWed] = "T4",
      [LocKey.DailyWeekdayThu] = "T5",
      [LocKey.DailyWeekdayFri] = "T6",
      [LocKey.DailyWeekdaySat] = "T7",
      [LocKey.DailyWeekdaySun] = "CN",
      [LocKey.DailyDayLabel] = "Ngày {0}",
      [LocKey.DailyClaimedTag] = "Đã nhận",
      [LocKey.DailyTodayTag] = "Hôm nay",
      [LocKey.DailyMissedTag] = "Đã lỡ",
      [LocKey.DailyPassedTag] = "Đã qua",
      [LocKey.DailyProtectedTag] = "Đã giữ",
      [LocKey.DailySundayBadge] = "Quà Chủ Nhật",
      [LocKey.DailyClaimBtn] = "NHẬN QUÀ NGÀY {0}",
      [LocKey.DailyClaimWeekdayBtn] = "NHẬN QUÀ {0}",
      [LocKey.DailyClaimedCountdown] = "Quay lại sau {0}",
      [LocKey.DailyFreezeSavedBanner] = "Bùa Giữ Chuỗi đã cứu chuỗi! Nhận ngay quà hôm qua + hôm nay!",
      [LocKey.DailyMissedTitle] = "Bạn lỡ {0}! Dùng {1} Xu để giữ chuỗi & nhận bù quà?",
      [LocKey.DailyRecoverBtn] = "Điểm danh bù · {0} Xu",
      [LocKey.DailyRestartBtn] = "Bỏ qua & Nhận hôm nay",
      [LocKey.DailyClockTampered] = "Phát hiện sai lệch giờ thiết bị. Hãy bật đồng bộ giờ tự động để nhận quà.",
      [LocKey.DailyTotalLogins] = "Tổng ngày ghé chợ: {0} ngày",
      [LocKey.DailyMilestoneNext] = "Mốc {0} ngày: +{1} Xu",
      [LocKey.DailyMilestoneDone] = "Đã chinh phục toàn bộ mốc ghé chợ!",
      [LocKey.DailyToastClaimed] = "Nhận thành công +{0} Xu!",
      [LocKey.DailyToastClaimedItem] = "Chúc mừng! Nhận {0} và +{1} Xu!",
      [LocKey.DailyToastMilestone] = " (+{0} Xu mốc {1} ngày)",
      [LocKey.DailyRewardCoinsShort] = "{0} Xu",
      [LocKey.DailyRewardFreezeShort] = "{0} Xu\n+1 Bùa Giữ Chuỗi",
      [LocKey.DailyRewardLotusWeek1] = "Cây Bẹo Hoa Sen + 250 Xu",
      [LocKey.DailyRewardWeek2Chest] = "400 Xu + 1 Bùa",
      [LocKey.DailyFreezeInfoTip] = "Bùa Giữ Chuỗi tự động giữ chuỗi & nhận bù quà ngày lỡ nếu bạn nghỉ 1 ngày (tối đa 3 bùa).",
      [LocKey.DailySundayInfoTip] = "Quà Chủ Nhật: Tuần 1 tặng Cây Bẹo Hoa Sen + 250 Xu, từ Tuần 2+ tặng 400 Xu + 1 Bùa!",
      [LocKey.MenuStreakBadge] = "Chuỗi: {0} ngày",
      [LocKey.DailyFreezeBadge] = "Bùa: {0}/{1}",
      [LocKey.DailyToastCatchUp] = "Giữ chuỗi thành công! Nhận bù +{0} Xu (hôm qua + hôm nay)!"
    };

    private static readonly Dictionary<string, string> EnTable = new Dictionary<string, string>
    {
      // Main Menu & Level Select
      [LocKey.MenuPlay] = "PLAY",
      [LocKey.MenuLevels] = "LEVELS",
      [LocKey.LevelsTitle] = "SELECT LEVEL",
      [LocKey.LevelsLocked] = "LOCK",
      [LocKey.CommonClose] = "Close",
      [LocKey.CommonCloseUpper] = "CLOSE",

      // Settings
      [LocKey.SettingsTitle] = "SETTINGS",
      [LocKey.SettingsMusic] = "Music",
      [LocKey.SettingsSfx] = "SFX",
      [LocKey.SettingsLanguage] = "Language",
      [LocKey.SettingsLanguageValue] = "English",
      [LocKey.SettingsReset] = "Reset Progress",
      [LocKey.SettingsResetConfirm] = "Confirm Reset?",
      [LocKey.SettingsResetDone] = "Reset to 1-1!",

      // HUD & Tide
      [LocKey.BoardGoalBadge] = "GOAL",
      [LocKey.HudHintFree] = "FREE",
      [LocKey.HudTideHigh] = "High Tide ({0})",
      [LocKey.HudTideLow] = "Low Tide ({0})",
      [LocKey.HudWinDelivery] = "Delivery Complete!",
      [LocKey.HudWinChapterToast] = "Congratulations! Chapter 1 Complete!",

      // Interactive Tutorial
      [LocKey.TutorialSkip] = "Skip tutorial",
      [LocKey.TutorialSkipShort] = "Skip",
      [LocKey.TutorialStepCounter] = "Step {0}/{1}",
      [LocKey.TutorialHeaderLabel] = "Tutorial",
      [LocKey.TutorialNext] = "Next",
      [LocKey.TutorialReplay] = "Replay demo",
      [LocKey.TutorialSkipConfirmTitle] = "Skip tutorial?",
      [LocKey.TutorialSkipConfirmYes] = "Skip",
      [LocKey.TutorialSkipConfirmNo] = "Continue",

      [LocKey.TutBasicDraw] = "Hold Boat 1 and drag to draw a lane.",
      [LocKey.TutBasicRetract] = "Drag backward along the lane to retract.",
      [LocKey.TutBasicConnect] = "Connect the lane to GOAL.",
      [LocKey.TutBasicPlay] = "Press Play to launch the boat.",
      [LocKey.TutMultiAction] = "Connect boats in order 1 → 2 → 3 to GOAL.",
      [LocKey.TutMergeAction] = "Drag Boat 2 into lane 1 to merge.",
      [LocKey.TutTideShoal1] = "The tide gauge tracks High and Low Tide.",
      [LocKey.TutTideShoal2] = "Boats cross shoals only during High Tide.",
      [LocKey.TutTideBridge1] = "Boats pass under bridges only at Low Tide.",
      [LocKey.TutAnchor1] = "Draw a straight lane before dropping an Anchor.",
      [LocKey.TutAnchor2] = "Tap the Anchor button to select Anchor mode.",
      [LocKey.TutAnchor3] = "Tap a straight lane to drop the Anchor.",
      [LocKey.TutFixedMerge1] = "Fixed T-junctions lock the exit direction.",
      [LocKey.TutAsymTide1] = "Tide cycle changed here. Watch the count!",

      [LocKey.TutBasic1] = "This is Boat 1. Reach the GOAL.",
      [LocKey.TutBasic2] = "Demo: hold Boat 1 and drag to draw.",
      [LocKey.TutBasic3] = "Hold Boat 1 and drag to draw a lane.",
      [LocKey.TutBasic4] = "Demo: drag backward along the lane to retract.",
      [LocKey.TutBasic5] = "Drag backward to retract the last segment.",
      [LocKey.TutBasic6] = "The lane must connect to GOAL.",
      [LocKey.TutBasic7] = "Draw a lane from Boat 1 to GOAL.",
      [LocKey.TutBasic8] = "Press Play to launch the boat.",
      [LocKey.TutMulti1] = "Connect boats in order 1 → 2 → 3 to GOAL.",
      [LocKey.TutMulti2] = "Try connecting 1 → 2 → 3 to GOAL.",
      [LocKey.TutMerge1] = "Dragging lane 2 into lane 1 merges them.",
      [LocKey.TutMerge2] = "Hold Boat 2 and drag into lane 1 to merge.",

      // Chapter Victory
      [LocKey.VictoryRibbon] = "VICTORY!",
      [LocKey.VictoryBody] = "You completed all {0}/{0} levels\nChapter 1: Mekong Floating Market!",
      [LocKey.VictoryReplay] = "Replay",
      [LocKey.VictoryMenu] = "Main Menu",

      // Hint Booster
      [LocKey.HintAlreadyDone] = "Hinted path complete — press Play!",
      [LocKey.HintOutOfBoosters] = "{0} (Out of path boosters — beat a new level to earn more!)",
      [LocKey.HintTapMore] = "{0} (Tap again to reveal more!)",
      [LocKey.HintDefault] = "Hint: Guide all boats to the Mother Boat in order 1 → 2 → 3!",

      // 18 Chapter 1 Level Hints
      [LocKey.HintW101] = "Hint: Drag a straight channel from the boat to the Mother Boat!",
      [LocKey.HintW102] = "Hint: Weave an S-curve waterway around both palm islands!",
      [LocKey.HintW103] = "Hint: Merge Boat 2's lane up into Boat 1's trunk to form a T-junction!",
      [LocKey.HintW104] = "Hint: Red Boat (1) takes the fast route from the north; loop Yellow Boat (2) south to follow behind!",
      [LocKey.HintW105] = "Hint: Lead with Red (1), merge Yellow (2) from north, and loop Blue (3) around the southern island!",
      [LocKey.HintW106] = "Hint: Shoals need HIGH TIDE! Loop 2 extra tiles south to catch the High Tide window.",
      [LocKey.HintW107] = "Hint: Bridges need LOW TIDE! Loop Boat 1 by 2 tiles so both boats share the Low Tide window!",
      [LocKey.HintW108] = "Hint: Select Anchor mode and drop it before the shoal to wait 2 ticks for High Tide!",
      [LocKey.HintW109] = "Hint: Drop an Anchor ahead of Yellow Boat (2) so Red Boat (1) clears the fixed merge first!",
      [LocKey.HintW110] = "Hint: Route Red (1) over the vertical shoal; pass Yellow (2) under the Low Tide bridge, then Anchor before merging!",
      [LocKey.HintW111] = "Hint: Drop both Anchors on the two approach branches so both boats hit the shoal High and bridge Low!",
      [LocKey.HintW112] = "Hint: Anchor Red (1) and Yellow (2), then loop Blue (3) around the southern palm to catch the next Low Tide under the bridge!",
      [LocKey.HintW113] = "Hint: Anchor Red (1) from the north to clear the Low Tide bridge; sail Yellow (2) west and curve around behind Red!",
      [LocKey.HintW114] = "Hint: Both Red (1) and Blue (3) share ONE Anchor! Route Yellow (2) through the northern detour to cross between them.",
      [LocKey.HintW115] = "Hint: Asymmetric 2/6 tide! Use both Anchors and the lower bend so Boat 2 catches the second High Tide window.",
      [LocKey.HintW116] = "Hint: Anchor Boat 1 and Boat 2, then loop Boat 3 around the south corner to follow through the vertical bridge and shoal!",
      [LocKey.HintW117] = "Hint: Loop Blue (3) via the bottom fixed curve behind Red (1), and Anchor Yellow (2) on the top branch to merge cleanly!",
      [LocKey.HintW118] = "Hint: 3/6 Tide Finale! Place all 3 Anchors on the 3 branches, routing Boat 2 north and Boat 3 south to merge before the final shoal!",

      // Fail Reasons
      [LocKey.FailBrokenChannel] = "Broken waterway!",
      [LocKey.FailWrongSide] = "Wrong dock direction!",
      [LocKey.FailRanAground] = "Boat ran aground on a shoal!",
      [LocKey.FailHitBridge] = "Boat hit the low bridge!",
      [LocKey.FailCollision] = "Boats collided!",
      [LocKey.FailWrongOrder] = "Wrong docking order!",
      [LocKey.FailTimeout] = "Boats took too long!",
      [LocKey.FailDefault] = "Try again!",

      // GTA-Style Background Radio
      [LocKey.RadioTrack1] = "Mekong Morning",
      [LocKey.RadioTrack2] = "River Breeze",
      [LocKey.RadioTrack3] = "Sunny Market",
      [LocKey.RadioTrack4] = "River Sunset",

      [LocKey.RadioTitle] = "RIVER RADIO",
      [LocKey.RadioAddSlot] = "Add Music",
      [LocKey.RadioEmptySlot] = "Empty (+)",
      [LocKey.RadioVolume] = "Music Volume",
      [LocKey.RadioHoldHint] = "Hold a slot to manage",
      [LocKey.RadioPlaying] = "Playing",
      [LocKey.RadioPaused] = "Paused",
      [LocKey.RadioHiddenTag] = "Hidden",
      [LocKey.RadioNoAudioFile] = "No audio file imported",
      [LocKey.RadioButtonLabel] = "RADIO",
      [LocKey.RadioDefaultTag] = "Built-in",
      [LocKey.RadioCustomTag] = "Custom Track",

      [LocKey.RadioActionRename] = "Rename",
      [LocKey.RadioActionReplace] = "Replace File",
      [LocKey.RadioActionDelete] = "Delete",
      [LocKey.RadioActionHide] = "Hide Slot",
      [LocKey.RadioActionShow] = "Show Slot",
      [LocKey.RadioRenameTitle] = "TRACK DISPLAY NAME",
      [LocKey.RadioNamePlaceholder] = "Enter song title...",
      [LocKey.RadioSave] = "Save",
      [LocKey.RadioCancel] = "Cancel",
      [LocKey.RadioDeleteTitle] = "DELETE TRACK?",
      [LocKey.RadioDeleteConfirm] = "Remove \"{0}\" from the wheel and delete its stored file?",
      [LocKey.RadioReplaceFullTitle] = "CUSTOM SLOTS FULL (3/3)",
      [LocKey.RadioReplaceFullDesc] = "Choose an existing custom slot below to replace:",
      [LocKey.RadioCannotHideLast] = "At least 1 visible track must remain on the wheel!",

      [LocKey.RadioErrUnsupportedFormat] = "Only .mp3, .ogg, or .wav files are supported!",
      [LocKey.RadioErrTooLarge] = "File exceeds the {0} MB limit! Please pick a smaller file.",
      [LocKey.RadioErrInvalidAudio] = "Unable to decode this audio file. Try another MP3/OGG/WAV.",
      [LocKey.RadioErrPickerUnavailable] = "File picker is unavailable on this platform.",
      [LocKey.RadioMsgAdded] = "Added & playing: {0}",
      [LocKey.RadioMsgReplaced] = "Replaced track: {0}",
      [LocKey.RadioMsgDeleted] = "Removed \"{0}\".",
      [LocKey.RadioMsgRenamed] = "Renamed to \"{0}\".",

      // Floating Market Coins, Shop & Daily Rewards
      [LocKey.MenuShop] = "SHOP",
      [LocKey.MenuDaily] = "DAILY",
      [LocKey.CoinUnit] = "Coins",
      [LocKey.FreezeUnit] = "Freeze",
      [LocKey.HudWinCoins] = "Delivery Complete! +{0} Coins",
      [LocKey.HudWinCoinsMastery] = "Delivery Complete! +{0} Coins (+{1} No-Hint)",
      [LocKey.HudWinCoinClearTag] = "Level Clear Reward!",
      [LocKey.HudWinCoinMasteryTag] = "+{0} No-Hint Bonus",
      [LocKey.HudWinCoinReplayTag] = "Replay Bonus",
      [LocKey.HudWinCoinCapReached] = "Cleared! (Daily 5-replay Coin cap reached)",

      [LocKey.ShopTitle] = "FLOATING SHOP",
      [LocKey.ShopTabRiver] = "Rivers",
      [LocKey.ShopTabBoat] = "Boats",
      [LocKey.ShopTabProp] = "3D Props",
      [LocKey.ShopTabVfx] = "VFX & Perks",
      [LocKey.ShopBtnEquipped] = "Equipped",
      [LocKey.ShopBtnEquip] = "Equip",
      [LocKey.ShopBtnBuy] = "Buy · {0}",
      [LocKey.ShopBtnLockedPrice] = "{0} Coins",
      [LocKey.ShopBtnStackFull] = "Full {0}/{0}",
      [LocKey.ShopOwnedCount] = "Owned: {0}/{1}",
      [LocKey.ShopPreviewing] = "Preview: {0}",
      [LocKey.ShopTideHighBtn] = "High Tide",
      [LocKey.ShopTideLowBtn] = "Low Tide",
      [LocKey.ShopExclusiveDay7] = "Day 7 Gift",
      [LocKey.ShopToastBought] = "Unlocked & equipped {0}!",
      [LocKey.ShopToastEquipped] = "Equipped {0}.",
      [LocKey.ShopToastNeedCoins] = "Need {0} more Coins — clear levels or claim Daily!",
      [LocKey.ShopToastFreezeBought] = "Added 1 Streak Freeze ({0}/{1}).",
      [LocKey.ShopToastFreezeFull] = "Streak Freeze bag is full ({0}/{0})!",

      // Shop Catalog Item Names & Descriptions (18 items)
      ["shop.item.river_default.name"] = "Cai Rang Morning",
      ["shop.item.river_default.desc"] = "Traditional turquoise river waters of the Mekong morning market.",
      ["shop.item.river_sunset.name"] = "Hau River Sunset",
      ["shop.item.river_sunset.desc"] = "Warm violet twilight river bathed in golden rose sunset light.",
      ["shop.item.river_alluvial.name"] = "Alluvial Flood Season",
      ["shop.item.river_alluvial.desc"] = "Warm golden-brown Mekong silt river framed by lush emerald delta banks.",
      ["shop.item.river_lantern_night.name"] = "Lantern Night",
      ["shop.item.river_lantern_night.desc"] = "Deep indigo night river reflecting warm floating lantern glints.",

      ["shop.item.boat_default.name"] = "Mekong Timber",
      ["shop.item.boat_default.desc"] = "Classic high-contrast Red, Yellow, and Blue trading boats.",
      ["shop.item.boat_pastel.name"] = "Spring Pastel",
      ["shop.item.boat_pastel.desc"] = "Soft festive coral, buttercream, and mint painted boat hulls.",
      ["shop.item.boat_lacquer.name"] = "Royal Lacquer",
      ["shop.item.boat_lacquer.desc"] = "Obsidian black lacquer inlaid with 24K gold trim, ruby, and sapphire hulls.",
      ["shop.item.boat_lantern.name"] = "Night Market Glow",
      ["shop.item.boat_lantern.desc"] = "Deep twilight violet hulls glowing with neon orange, electric lime, and cyan.",

      ["shop.item.prop_fruit_default.name"] = "Classic Fruit Poles",
      ["shop.item.prop_fruit_default.desc"] = "Traditional bamboo display poles hoisting watermelons and pineapples.",
      ["shop.item.prop_lotus.name"] = "Pink Lotus Pole",
      ["shop.item.prop_lotus.desc"] = "Blooming pink lotus flower & pad mounted cleanly on each boat (Free on Day 7!).",
      ["shop.item.prop_lantern.name"] = "Festive Lantern Pole",
      ["shop.item.prop_lantern.desc"] = "Glowing red festival lanterns with gold trim hung above the boats.",
      ["shop.item.prop_apricot.name"] = "Tet Apricot Blossom",
      ["shop.item.prop_apricot.desc"] = "Lucky golden five-petal Tet apricot blossoms crowning the bamboo poles.",
      ["shop.item.prop_dragon_prow.name"] = "Golden Dragon Prow",
      ["shop.item.prop_dragon_prow.desc"] = "Gilded low-poly dragon figurehead mounted on the Mother Boat bow.",

      ["shop.item.vfx_default.name"] = "White Foam",
      ["shop.item.vfx_default.desc"] = "Crisp white water ripples and golden star bursts upon docking.",
      ["shop.item.vfx_jade.name"] = "Jade Ripples",
      ["shop.item.vfx_jade.desc"] = "Cool jade-tinted stern wakes and shimmering emerald dock sparks.",
      ["shop.item.vfx_apricot_petal.name"] = "Apricot Petals",
      ["shop.item.vfx_apricot_petal.desc"] = "Festive five-petal golden apricot blossoms bursting at every dock.",
      ["shop.item.vfx_firefly.name"] = "River Fireflies",
      ["shop.item.vfx_firefly.desc"] = "Soft chartreuse firefly glints drifting above your wakes and docks.",
      ["shop.item.perk_streak_freeze.name"] = "Streak Freeze Charm",
      ["shop.item.perk_streak_freeze.desc"] = "Auto-saves your streak & grants yesterday's missed reward if you miss 1 day (max 3).",

      // Daily Rewards
      [LocKey.DailyTitle] = "DAILY MARKET",
      [LocKey.DailySubtitle] = "Calendar week check-in · Repeats every week",
      [LocKey.DailyWeekBadge] = "Week {0} · Repeats weekly",
      [LocKey.DailyDateRange] = "{0} – {1}",
      [LocKey.DailyWeekdayMon] = "Mon",
      [LocKey.DailyWeekdayTue] = "Tue",
      [LocKey.DailyWeekdayWed] = "Wed",
      [LocKey.DailyWeekdayThu] = "Thu",
      [LocKey.DailyWeekdayFri] = "Fri",
      [LocKey.DailyWeekdaySat] = "Sat",
      [LocKey.DailyWeekdaySun] = "Sun",
      [LocKey.DailyDayLabel] = "Day {0}",
      [LocKey.DailyClaimedTag] = "Claimed",
      [LocKey.DailyTodayTag] = "Today",
      [LocKey.DailyMissedTag] = "Missed",
      [LocKey.DailyPassedTag] = "Passed",
      [LocKey.DailyProtectedTag] = "Saved",
      [LocKey.DailySundayBadge] = "Sunday Grand",
      [LocKey.DailyClaimBtn] = "CLAIM DAY {0}",
      [LocKey.DailyClaimWeekdayBtn] = "CLAIM {0}",
      [LocKey.DailyClaimedCountdown] = "Next reward in {0}",
      [LocKey.DailyFreezeSavedBanner] = "Streak Shield saved your streak! Claim yesterday's + today's rewards!",
      [LocKey.DailyMissedTitle] = "Missed {0}! Spend {1} Coins to save streak & claim both days?",
      [LocKey.DailyRecoverBtn] = "Recover · {0} Coins",
      [LocKey.DailyRestartBtn] = "Skip & Claim Today",
      [LocKey.DailyClockTampered] = "Clock tamper detected. Enable automatic time sync to claim.",
      [LocKey.DailyTotalLogins] = "Total market visits: {0} days",
      [LocKey.DailyMilestoneNext] = "Day {0} milestone: +{1} Coins",
      [LocKey.DailyMilestoneDone] = "All cumulative milestones unlocked!",
      [LocKey.DailyToastClaimed] = "Claimed +{0} Coins!",
      [LocKey.DailyToastClaimedItem] = "Congrats! Unlocked {0} & +{1} Coins!",
      [LocKey.DailyToastMilestone] = " (+{0} milestone bonus)",
      [LocKey.DailyRewardCoinsShort] = "{0}",
      [LocKey.DailyRewardFreezeShort] = "{0} Coins\n+1 Streak Shield",
      [LocKey.DailyRewardLotusWeek1] = "Lotus Pole + 250 Coins",
      [LocKey.DailyRewardWeek2Chest] = "400 Coins + 1 Freeze",
      [LocKey.DailyFreezeInfoTip] = "Streak Shield auto-saves your streak & grants yesterday's missed reward if you miss 1 day (max 3).",
      [LocKey.DailySundayInfoTip] = "Sunday Grand: Week 1 grants Pink Lotus Pole + 250 Coins; Week 2+ grants 400 Coins + 1 Shield!",
      [LocKey.MenuStreakBadge] = "Streak: {0} days",
      [LocKey.DailyFreezeBadge] = "Shield: {0}/{1}",
      [LocKey.DailyToastCatchUp] = "Streak saved! Claimed +{0} Coins (yesterday + today)!"
    };

    public static GameLanguage Current
    {
      get => (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(PrefKeyLang, (int)GameLanguage.Vi), 0, 1);
      private set
      {
        PlayerPrefs.SetInt(PrefKeyLang, (int)value);
        PlayerPrefs.Save();
        OnLanguageChanged?.Invoke();
      }
    }

    public static bool IsEnglish => Current == GameLanguage.En;

    public static void SetLanguage(GameLanguage lang)
    {
      if (Current == lang) return;
      Current = lang;
    }

    public static void ToggleLanguage()
    {
      Current = IsEnglish ? GameLanguage.Vi : GameLanguage.En;
    }

    /// <summary>Looks up a localized string by key; falls back to Vietnamese, then raw key if missing.</summary>
    public static string Get(string key)
    {
      if (string.IsNullOrEmpty(key)) return string.Empty;

      Dictionary<string, string> active = IsEnglish ? EnTable : ViTable;
      if (active.TryGetValue(key, out string val)) return val;
      if (ViTable.TryGetValue(key, out string fallback)) return fallback;
      return key;
    }

    /// <summary>Safely looks up and formats a localized string with format arguments {0}, {1}, ...</summary>
    public static string Format(string key, params object[] args)
    {
      string template = Get(key);
      if (args == null || args.Length == 0) return template;
      try
      {
        return string.Format(template, args);
      }
      catch (FormatException)
      {
        return template;
      }
    }

    /// <summary>Null-safe helper to assign a localized string to a TMP_Text.</summary>
    public static void Apply(TMP_Text target, string key)
    {
      if (target != null) target.text = Get(key);
    }

    /// <summary>Null-safe helper to format and assign a localized string to a TMP_Text.</summary>
    public static void ApplyFormat(TMP_Text target, string key, params object[] args)
    {
      if (target != null) target.text = Format(key, args);
    }

    /// <summary>Looks up a level-specific gameplay hint by level ID (e.g. "w1-01" -> "hint.w1-01").</summary>
    public static string GetLevelHint(string levelId)
    {
      if (!string.IsNullOrEmpty(levelId))
      {
        string key = HintKeyPrefix + levelId;
        Dictionary<string, string> active = IsEnglish ? EnTable : ViTable;
        if (active.TryGetValue(key, out string val)) return val;
        if (ViTable.TryGetValue(key, out string fallback)) return fallback;
      }
      return Get(LocKey.HintDefault);
    }

    /// <summary>Maps a GheGame.Core.FailReason enum directly to its localized message.</summary>
    public static string GetFailReason(FailReason reason)
    {
      switch (reason)
      {
        case FailReason.BrokenChannel: return Get(LocKey.FailBrokenChannel);
        case FailReason.WrongSide: return Get(LocKey.FailWrongSide);
        case FailReason.RanAground: return Get(LocKey.FailRanAground);
        case FailReason.HitBridge: return Get(LocKey.FailHitBridge);
        case FailReason.Collision: return Get(LocKey.FailCollision);
        case FailReason.WrongOrder: return Get(LocKey.FailWrongOrder);
        case FailReason.Timeout: return Get(LocKey.FailTimeout);
        default: return Get(LocKey.FailDefault);
      }
    }
  }
}