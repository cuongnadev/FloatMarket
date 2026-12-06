package com.floatmarket.audio;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.ContentResolver;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;
import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.util.Locale;

/**
 * Android Storage Access Framework (SAF) audio file picker for Float Market Radio.
 * Copies the user-selected MP3/OGG/WAV into a capped staging path inside persistentDataPath.
 */
public class FloatMarketAudioPickerFragment extends Fragment {
    private static final int REQ_CODE = 42081;
    private static final String TAG = "FloatMarketAudioPickerFrag";

    private String targetGameObject;
    private String callbackMethod;
    private String stagingBasePath;
    private long maxBytes;

    public static void pickAudio(String gameObjectName, String method, String stagingBasePath, long maxFileSizeBytes) {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) {
            UnityPlayer.UnitySendMessage(gameObjectName, method, "ERR|UNAVAILABLE");
            return;
        }

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                FragmentManager fm = activity.getFragmentManager();
                FloatMarketAudioPickerFragment existing = (FloatMarketAudioPickerFragment) fm.findFragmentByTag(TAG);
                if (existing != null) {
                    fm.beginTransaction().remove(existing).commitAllowingStateLoss();
                }

                FloatMarketAudioPickerFragment frag = new FloatMarketAudioPickerFragment();
                Bundle args = new Bundle();
                args.putString("go", gameObjectName);
                args.putString("cb", method);
                args.putString("path", stagingBasePath);
                args.putLong("max", maxFileSizeBytes);
                frag.setArguments(args);

                fm.beginTransaction().add(frag, TAG).commitAllowingStateLoss();
            }
        });
    }

    @Override
    public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Bundle args = getArguments();
        if (args != null) {
            targetGameObject = args.getString("go");
            callbackMethod = args.getString("cb");
            stagingBasePath = args.getString("path");
            maxBytes = args.getLong("max", 15L * 1024L * 1024L);
        }

        Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType("audio/*");
        intent.putExtra(Intent.EXTRA_MIME_TYPES, new String[]{"audio/mpeg", "audio/ogg", "audio/wav", "audio/x-wav", "application/ogg"});
        try {
            startActivityForResult(intent, REQ_CODE);
        } catch (Exception e) {
            finishWith("ERR|UNAVAILABLE");
        }
    }

    @Override
    public void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQ_CODE) return;

        if (resultCode != Activity.RESULT_OK || data == null || data.getData() == null) {
            finishWith("CANCEL");
            return;
        }

        final Uri uri = data.getData();
        final Activity activity = getActivity();
        if (activity == null) {
            finishWith("ERR|UNAVAILABLE");
            return;
        }

        new Thread(new Runnable() {
            @Override
            public void run() {
                String result = copyUriToStaging(activity.getContentResolver(), uri);
                finishWith(result);
            }
        }).start();
    }

    private String copyUriToStaging(ContentResolver cr, Uri uri) {
        String displayName = queryDisplayName(cr, uri);
        String ext = getSupportedExtension(displayName, cr.getType(uri));
        if (ext == null) {
            return "ERR|UNSUPPORTED";
        }

        long reportedSize = queryFileSize(cr, uri);
        if (reportedSize > 0 && reportedSize > maxBytes) {
            return "ERR|TOO_LARGE";
        }

        String finalStaging = stagingBasePath + ext;
        File outFile = new File(finalStaging);
        if (outFile.getParentFile() != null) {
            outFile.getParentFile().mkdirs();
        }

        InputStream in = null;
        FileOutputStream out = null;
        try {
            in = cr.openInputStream(uri);
            if (in == null) return "ERR|IO";

            out = new FileOutputStream(outFile);
            byte[] buf = new byte[16384];
            long total = 0;
            int read;
            while ((read = in.read(buf)) != -1) {
                total += read;
                if (total > maxBytes) {
                    closeQuiet(out);
                    outFile.delete();
                    return "ERR|TOO_LARGE";
                }
                out.write(buf, 0, read);
            }
            out.flush();

            String cleanName = (displayName != null && !displayName.trim().isEmpty())
                    ? displayName.replace("|", "_")
                    : ("track" + ext);
            return "OK|" + cleanName + "|" + finalStaging;
        } catch (Exception e) {
            if (outFile.exists()) outFile.delete();
            return "ERR|IO";
        } finally {
            closeQuiet(in);
            closeQuiet(out);
        }
    }

    private String queryDisplayName(ContentResolver cr, Uri uri) {
        Cursor c = null;
        try {
            c = cr.query(uri, new String[]{OpenableColumns.DISPLAY_NAME}, null, null, null);
            if (c != null && c.moveToFirst()) {
                return c.getString(0);
            }
        } catch (Exception ignored) {
        } finally {
            if (c != null) c.close();
        }
        return null;
    }

    private long queryFileSize(ContentResolver cr, Uri uri) {
        Cursor c = null;
        try {
            c = cr.query(uri, new String[]{OpenableColumns.SIZE}, null, null, null);
            if (c != null && c.moveToFirst() && !c.isNull(0)) {
                return c.getLong(0);
            }
        } catch (Exception ignored) {
        } finally {
            if (c != null) c.close();
        }
        return -1;
    }

    private String getSupportedExtension(String name, String mime) {
        if (name != null) {
            String lower = name.toLowerCase(Locale.US);
            if (lower.endsWith(".mp3")) return ".mp3";
            if (lower.endsWith(".ogg")) return ".ogg";
            if (lower.endsWith(".wav")) return ".wav";
        }
        if (mime != null) {
            String m = mime.toLowerCase(Locale.US);
            if (m.contains("mpeg") || m.equals("audio/mp3")) return ".mp3";
            if (m.contains("ogg")) return ".ogg";
            if (m.contains("wav")) return ".wav";
        }
        return null;
    }

    private void finishWith(final String payload) {
        if (targetGameObject != null && callbackMethod != null) {
            UnityPlayer.UnitySendMessage(targetGameObject, callbackMethod, payload);
        }
        Activity activity = getActivity();
        if (activity != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        getFragmentManager().beginTransaction().remove(FloatMarketAudioPickerFragment.this).commitAllowingStateLoss();
                    } catch (Exception ignored) {
                    }
                }
            });
        }
    }

    private static void closeQuiet(InputStream s) {
        try { if (s != null) s.close(); } catch (Exception ignored) {}
    }

    private static void closeQuiet(FileOutputStream s) {
        try { if (s != null) s.close(); } catch (Exception ignored) {}
    }
}
