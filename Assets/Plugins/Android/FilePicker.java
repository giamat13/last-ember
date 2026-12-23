package com.giamat13.lastember;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** Android's own file picker. FileDialog.cs starts it and reads the answer from `state` and `path`. */
public class FilePicker extends Fragment {
    public static final int WAITING = 0, DONE = 1, CANCELLED = 2, FAILED = 3;
    public static volatile int state;
    /** Import: the copy the game may read. Export: the file to copy out. */
    public static volatile String path;

    private static String folder;
    private static boolean saving;

    /** Lets the player choose a file and copies it into the folder, under its own name. */
    public static void open(Activity activity, String toFolder) {
        folder = toFolder;
        start(activity, false);
    }

    /** Lets the player choose a place and copies the file there. */
    public static void save(Activity activity, String file) {
        path = file;
        start(activity, true);
    }

    private static void start(final Activity activity, boolean save) {
        saving = save;
        state = WAITING;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    activity.getFragmentManager().beginTransaction().add(new FilePicker(), "FilePicker").commitAllowingStateLoss();
                } catch (Exception e) {
                    fail(e);
                }
            }
        });
    }

    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        if (saved != null) return; // Android rebuilt the screen; the answer still comes to onActivityResult
        Intent intent = new Intent(saving ? Intent.ACTION_CREATE_DOCUMENT : Intent.ACTION_OPEN_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType(saving ? "application/octet-stream" : "*/*"); // Android knows no type for .ember
        if (saving) intent.putExtra(Intent.EXTRA_TITLE, new File(path).getName());
        try {
            startActivityForResult(intent, 1);
        } catch (Exception e) {
            fail(e);
        }
    }

    @Override public void onActivityResult(int request, int result, Intent data) {
        final Activity activity = getActivity();
        final Uri uri = result == Activity.RESULT_OK && data != null ? data.getData() : null;
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
        if (uri == null || (saving ? path : folder) == null) { // no path: the game was restarted meanwhile
            state = CANCELLED;
            return;
        }
        new Thread(new Runnable() { // the file can be in a cloud drive
            @Override public void run() {
                try {
                    if (saving) {
                        try (InputStream in = new FileInputStream(path);
                             OutputStream out = activity.getContentResolver().openOutputStream(uri, "wt")) {
                            copy(in, out);
                        }
                    } else {
                        File file = new File(folder, nameOf(activity, uri));
                        try (InputStream in = activity.getContentResolver().openInputStream(uri);
                             OutputStream out = new FileOutputStream(file)) {
                            copy(in, out);
                        }
                        path = file.getPath();
                    }
                    state = DONE;
                } catch (Exception e) {
                    fail(e);
                }
            }
        }).start();
    }

    private static String nameOf(Activity activity, Uri uri) {
        String name = null;
        try (Cursor c = activity.getContentResolver().query(uri, new String[] {OpenableColumns.DISPLAY_NAME}, null, null, null)) {
            if (c != null && c.moveToFirst()) name = c.getString(0);
        }
        // the name comes from another app: it must not lead out of the folder
        name = name == null ? "" : new File(name).getName();
        return name.isEmpty() || name.equals(".") || name.equals("..") ? "Imported World.ember" : name;
    }

    private static void copy(InputStream in, OutputStream out) throws java.io.IOException {
        byte[] buffer = new byte[65536];
        for (int n; (n = in.read(buffer)) > 0; ) out.write(buffer, 0, n);
    }

    private static void fail(Exception e) {
        android.util.Log.w("LastEmber", "File picker failed", e);
        state = FAILED;
    }
}
