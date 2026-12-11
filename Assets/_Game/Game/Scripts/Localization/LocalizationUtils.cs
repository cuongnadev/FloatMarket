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

      // Tool Mode Tips
      [LocKey.TipModePlace] = "Chế độ Vẽ: vuốt nối luồng (kéo ngược để xóa mượt), chạm mảnh để xóa hoặc đổi chiều Ngã 3!",
      [LocKey.TipModeErase] = "Chế độ Xóa: chạm hoặc vuốt lên luồng / Mỏ Neo để thu hồi mảnh!",
      [LocKey.TipModeAnchor] = "Chế độ Mỏ Neo: chạm vào 1 ô luồng thẳng để thả Neo (hãm ghe 2 nhịp)!",

      // 3-Tab Game Guide
      [LocKey.GuideTitle] = "HƯỚNG DẪN CHƠI",
      [LocKey.GuideGotIt] = "ĐÃ HIỂU!",
      [LocKey.GuideTabBasics] = "1. Cơ bản",
      [LocKey.GuideTabTide] = "2. Thủy triều",
      [LocKey.GuideTabAnchor] = "3. Mỏ Neo",

      [LocKey.GuideGoalTitle] = "Mục tiêu & Đích đến",
      [LocKey.GuideGoalDesc] = "Dẫn các ghe con cập vào bến Ghe Sỉ (biển ĐÍCH) theo đúng thứ tự ô số 1 → 2 → 3.",
      [LocKey.GuidePlaceTitle] = "Vuốt nối luồng & Rút sửa nhanh",
      [LocKey.GuidePlaceDesc] = "Chạm giữ từ ghe hoặc ô nước rồi vuốt để nối luồng, kéo ngược lại dọc đường để rút bớt, chạm Ngã 3 để đổi hướng!",
      [LocKey.GuideEraseTitle] = "Xóa nhanh & Ngân sách mảnh",
      [LocKey.GuideEraseDesc] = "Số góc dưới-trái là ngân sách mảnh. Kéo lùi, chạm 1 lần vào mảnh đã đặt, bật nút Xóa (↑) hoặc bấm Undo / Reset để sửa.",
      [LocKey.GuidePlayTitle] = "Khởi hành & Tua nhanh 2x",
      [LocKey.GuidePlayDesc] = "Xếp xong bấm nút La bàn Xanh để tất cả ghe cùng xuất phát. Lúc ghe chạy có thể bấm 2x để tua nhanh, hoặc bấm Dừng để chỉnh lại.",
      [LocKey.GuideHintTitle] = "Booster Gợi ý đường đi",
      [LocKey.GuideHintDesc] = "Bí đường? Bấm nút Bóng đèn để hiện chuỗi chấm sáng vàng dẫn lối (3 màn đầu miễn phí, qua màn mới được thưởng thêm lượt).",

      [LocKey.GuideTideCycleTitle] = "Chu kỳ Nước Lớn / Nước Ròng",
      [LocKey.GuideTideCycleDesc] = "Theo chu kỳ con nước (mặc định 2 nhịp Nước Lớn, 2 nhịp Nước Ròng — các màn cuối có thể lệch pha 2/6 hoặc 3/6), mực nước đổi pha tự động. Hãy xem đồng hồ đếm ngược ở thanh dưới!",
      [LocKey.GuideShoalTitle] = "Bãi Nông (Cát vàng ngầm)",
      [LocKey.GuideShoalDesc] = "Chỉ đi qua được khi NƯỚC LỚN (nước sâu che kín bãi cát). Nếu ghe đi vào lúc Nước Ròng sẽ bị mắc cạn!",
      [LocKey.GuideBridgeTitle] = "Gầm Cầu Gỗ",
      [LocKey.GuideBridgeDesc] = "Chỉ chui lọt được khi NƯỚC RÒNG (mực nước hạ thấp). Nếu đi qua lúc Nước Lớn ghe sẽ đụng gầm cầu!",

      [LocKey.GuideAnchorTitle] = "Thả Mỏ Neo hãm 2 nhịp",
      [LocKey.GuideAnchorDesc] = "Bật nút Mỏ Neo ở góc dưới-trái rồi chạm lên một ô luồng thẳng. Ghe chạy vào sẽ dừng chờ đúng 2 nhịp (~2 → ~1) rồi mới đi tiếp.",
      [LocKey.GuideAnchorTipTitle] = "Mẹo nhường đường & Canh nước",
      [LocKey.GuideAnchorTipDesc] = "Dùng Mỏ Neo hãm ghe lại để đợi đúng pha Nước Lớn / Nước Ròng, hoặc nhường ghe số nhỏ hơn nhập làn trước tránh va chạm!",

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
      [LocKey.RadioMsgRenamed] = "Đã đổi tên thành \"{0}\"."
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

      // Tool Tips (U3)
      [LocKey.TipModePlace] = "Place Mode: drag to connect lanes (drag back to peel!), tap a tile to erase or flip a T-junction!",
      [LocKey.TipModeErase] = "Erase Mode: tap or drag over lanes / Anchors to reclaim pieces!",
      [LocKey.TipModeAnchor] = "Anchor Mode: tap a straight lane to drop an Anchor (pauses boats 2 ticks)!",

      // 3-Tab Game Guide (U3)
      [LocKey.GuideTitle] = "HOW TO PLAY",
      [LocKey.GuideGotIt] = "GOT IT!",
      [LocKey.GuideTabBasics] = "1. Basics",
      [LocKey.GuideTabTide] = "2. Tides",
      [LocKey.GuideTabAnchor] = "3. Anchor",

      [LocKey.GuideGoalTitle] = "Goal & Docking Order",
      [LocKey.GuideGoalDesc] = "Guide all small boats into the Mother Boat (GOAL) dock slots in exact order 1 → 2 → 3.",
      [LocKey.GuidePlaceTitle] = "Smooth Swipe & Backtrack Erase",
      [LocKey.GuidePlaceDesc] = "Drag from a boat or water tile to connect lanes. Drag backward along your path to peel smoothly, or tap a T-junction to flip its arrow!",
      [LocKey.GuideEraseTitle] = "Quick Erase & Piece Budget",
      [LocKey.GuideEraseDesc] = "Bottom-left shows your remaining pieces. Drag back, tap any placed lane once to erase, use Erase (↑), or Undo / Reset anytime.",
      [LocKey.GuidePlayTitle] = "Launch & 2x Fast Forward",
      [LocKey.GuidePlayDesc] = "Tap the green Compass button to launch all boats together. Tap 2x to speed up, or tap Stop to return and edit.",
      [LocKey.GuideHintTitle] = "Visual Path Hint Booster",
      [LocKey.GuideHintDesc] = "Stuck? Tap the Lightbulb to reveal glowing golden dotted path hints (FREE on the first 3 levels; earn +1 for each new level cleared!).",

      [LocKey.GuideTideCycleTitle] = "High & Low Tide Cycle",
      [LocKey.GuideTideCycleDesc] = "The river alternates periodically between High Tide and Low Tide (usually every 2 ticks, or asymmetric cycles 2/6 and 3/6 in later stages). Watch the tide badge on the bottom bar!",
      [LocKey.GuideShoalTitle] = "Sand Shoal",
      [LocKey.GuideShoalDesc] = "Boats can ONLY cross a shoal during HIGH TIDE (deep water covers the sand). Crossing on Low Tide causes boats to run aground!",
      [LocKey.GuideBridgeTitle] = "Low Wooden Bridge",
      [LocKey.GuideBridgeDesc] = "Boats can ONLY pass under a bridge during LOW TIDE. Passing on High Tide causes boats to hit the bridge!",

      [LocKey.GuideAnchorTitle] = "Drop Anchor to Pause 2 Ticks",
      [LocKey.GuideAnchorDesc] = "Select Anchor mode at bottom-left, then tap any straight lane. Any boat entering pauses for 2 ticks (~2 → ~1) before moving on.",
      [LocKey.GuideAnchorTipTitle] = "Timing & Yielding Tips",
      [LocKey.GuideAnchorTipDesc] = "Use Anchors to wait for High/Low Tide, or delay a higher-numbered boat so boat 1 merges first without colliding!",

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
      [LocKey.RadioMsgRenamed] = "Renamed to \"{0}\"."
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