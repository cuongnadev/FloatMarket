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