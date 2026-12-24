using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Writes the sounds that the game's own synth code makes (Sfx*.cs) as raw files; Tools/import_game_sounds.py turns them into WAVs.</summary>
public static class SoundDesignExport
{
    [MenuItem("Tools/Sound Design/Export code-made sounds")]
    public static void Export()
    {
        string dir = Path.Combine(Application.dataPath, "../Temp/SoundExport");
        Directory.CreateDirectory(dir);
        Write(dir, "ui_countdown_beep_01", Sfx.BeepClip);
        Write(dir, "ui_countdown_go_01", Sfx.BeepGoClip);
        Write(dir, "ui_jingle_win_01", Sfx.WinJingleClip);
        Write(dir, "ui_jingle_gameover_01", Sfx.LoseJingleClip);
        Write(dir, "sfx_turbo_blowoff_01", Sfx.BlowoffClip);
        Write(dir, "sfx_wind_loop_01", Sfx.WindLoop);
        Write(dir, "foley_brake_squeal_01", Sfx.BrakeClip);
        Write(dir, "foley_tyre_screech_01", Sfx.SkidLoop);
        Debug.Log("Exported to " + dir);
    }

    private static void Write(string dir, string name, AudioClip clip)
    {
        float[] data = new float[clip.samples * clip.channels];
        clip.GetData(data, 0);
        using BinaryWriter w = new BinaryWriter(File.Create($"{dir}/{name}.{clip.frequency}.{clip.channels}.f32"));
        foreach (float v in data) w.Write(v);
    }
}
