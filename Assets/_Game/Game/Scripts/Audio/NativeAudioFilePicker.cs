using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Mở hộp thoại chọn file nhạc gốc của hệ điều hành (Windows File Explorer / Android Storage Access Framework).
  /// Chỉ cho phép chọn các định dạng audio Unity đọc trực tiếp ổn định (.mp3, .ogg, .wav).
  /// </summary>
  public static class NativeAudioFilePicker
  {
    /// <summary>
    /// Hook cho Editor script đăng ký dùng EditorUtility.OpenFilePanel khi chạy Play Mode trong Unity Editor.
    /// </summary>
    public static Func<string> EditorPickerOverride;

    public sealed class PickResult
    {
      public bool Cancelled;
      public string FilePath;
      public string OriginalFileName;
      public bool IsStagingFile;
      public string ErrorCode; // null nếu thành công, hoặc "UNSUPPORTED" / "TOO_LARGE" / "UNAVAILABLE" / "IO"
    }

    private sealed class AndroidPickerBridge : MonoBehaviour
    {
      private Action<PickResult> _callback;
      private string _stagingPath;

      public void StartAndroidPick(string stagingPath, long maxBytes, Action<PickResult> callback)
      {
        _stagingPath = stagingPath;
        _callback = callback;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
          using (var cls = new AndroidJavaClass("com.floatmarket.audio.FloatMarketAudioPickerFragment"))
          {
            cls.CallStatic("pickAudio", gameObject.name, "OnAndroidPickCompleted", stagingPath, maxBytes);
          }
        }
        catch (Exception)
        {
          Dispatch(new PickResult { ErrorCode = "UNAVAILABLE" });
        }
#else
        Dispatch(new PickResult { ErrorCode = "UNAVAILABLE" });
#endif
      }

      // Được Android Fragment gọi lại qua UnityPlayer.UnitySendMessage
      public void OnAndroidPickCompleted(string payload)
      {
        if (string.IsNullOrEmpty(payload) || payload == "CANCEL")
        {
          Dispatch(new PickResult { Cancelled = true });
          return;
        }

        if (payload.StartsWith("ERR|", StringComparison.Ordinal))
        {
          string code = payload.Substring(4);
          Dispatch(new PickResult { ErrorCode = code });
          return;
        }

        if (payload.StartsWith("OK|", StringComparison.Ordinal))
        {
          int sep = payload.IndexOf('|', 3);
          string origName = sep > 3 ? payload.Substring(3, sep - 3) : Path.GetFileName(_stagingPath);
          string filePath = sep > 3 && sep + 1 < payload.Length ? payload.Substring(sep + 1) : _stagingPath;
          Dispatch(new PickResult
          {
            FilePath = filePath,
            OriginalFileName = origName,
            IsStagingFile = true
          });
          return;
        }

        Dispatch(new PickResult { ErrorCode = "IO" });
      }

      private void Dispatch(PickResult result)
      {
        Action<PickResult> cb = _callback;
        _callback = null;
        Destroy(gameObject);
        cb?.Invoke(result);
      }
    }

    public static void PickAudioFile(long maxFileSizeBytes, string androidStagingDir, Action<PickResult> onCompleted)
    {
      if (onCompleted == null) return;

#if UNITY_EDITOR
      if (EditorPickerOverride != null)
      {
        string savedCwd = Environment.CurrentDirectory;
        string selected = null;
        try
        {
          selected = EditorPickerOverride.Invoke();
        }
        finally
        {
          try { Environment.CurrentDirectory = savedCwd; } catch (Exception) { }
        }

        if (string.IsNullOrEmpty(selected))
        {
          onCompleted(new PickResult { Cancelled = true });
        }
        else
        {
          onCompleted(new PickResult
          {
            FilePath = selected,
            OriginalFileName = Path.GetFileName(selected),
            IsStagingFile = false
          });
        }
        return;
      }
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
      PickWindowsFile(onCompleted);
#elif UNITY_ANDROID && !UNITY_EDITOR
      Directory.CreateDirectory(androidStagingDir);
      string stagingPath = Path.Combine(androidStagingDir, $"pick_{Guid.NewGuid():N}");
      var bridgeGo = new GameObject("AudioPicker_Bridge");
      UnityEngine.Object.DontDestroyOnLoad(bridgeGo);
      var bridge = bridgeGo.AddComponent<AndroidPickerBridge>();
      bridge.StartAndroidPick(stagingPath, maxFileSizeBytes, onCompleted);
#else
      onCompleted(new PickResult { ErrorCode = "UNAVAILABLE" });
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private const int OfnExplorer = 0x00080000;
    private const int OfnFileMustExist = 0x00001000;
    private const int OfnPathMustExist = 0x00000800;
    private const int OfnNoChangeDir = 0x00000008;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
      public int lStructSize;
      public IntPtr hwndOwner;
      public IntPtr hInstance;
      [MarshalAs(UnmanagedType.LPWStr)] public string lpstrFilter;
      public IntPtr lpstrCustomFilter;
      public int nMaxCustFilter;
      public int nFilterIndex;
      public IntPtr lpstrFile;
      public int nMaxFile;
      [MarshalAs(UnmanagedType.LPWStr)] public string lpstrFileTitle;
      public int nMaxFileTitle;
      [MarshalAs(UnmanagedType.LPWStr)] public string lpstrInitialDir;
      [MarshalAs(UnmanagedType.LPWStr)] public string lpstrTitle;
      public int Flags;
      public short nFileOffset;
      public short nFileExtension;
      [MarshalAs(UnmanagedType.LPWStr)] public string lpstrDefExt;
      public IntPtr lCustData;
      public IntPtr lpfnHook;
      [MarshalAs(UnmanagedType.LPWStr)] public string lpTemplateName;
      public IntPtr pvReserved;
      public int dwReserved;
      public int FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetOpenFileNameW(ref OpenFileName ofn);

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    private static void PickWindowsFile(Action<PickResult> onCompleted)
    {
      const int maxChars = 1024;
      string savedCwd = Environment.CurrentDirectory;
      IntPtr fileBuffer = Marshal.AllocHGlobal(maxChars * sizeof(char));
      try
      {
        Marshal.Copy(new short[maxChars], 0, fileBuffer, maxChars);
        var ofn = new OpenFileName
        {
          lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
          hwndOwner = GetActiveWindow(),
          lpstrFilter = "Audio Files (*.mp3;*.ogg;*.wav)\0*.mp3;*.ogg;*.wav\0All Files (*.*)\0*.*\0\0",
          nFilterIndex = 1,
          lpstrFile = fileBuffer,
          nMaxFile = maxChars,
          lpstrInitialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
          lpstrTitle = "Select Music Track (.mp3, .ogg, .wav)",
          Flags = OfnExplorer | OfnFileMustExist | OfnPathMustExist | OfnNoChangeDir
        };

        bool ok = GetOpenFileNameW(ref ofn);
        if (!ok)
        {
          onCompleted(new PickResult { Cancelled = true });
          return;
        }

        string selected = Marshal.PtrToStringUni(ofn.lpstrFile);
        if (string.IsNullOrEmpty(selected))
        {
          onCompleted(new PickResult { Cancelled = true });
          return;
        }

        onCompleted(new PickResult
        {
          FilePath = selected,
          OriginalFileName = Path.GetFileName(selected),
          IsStagingFile = false
        });
      }
      finally
      {
        try { Environment.CurrentDirectory = savedCwd; } catch (Exception) { }
        Marshal.FreeHGlobal(fileBuffer);
      }
    }
#endif
  }
}
