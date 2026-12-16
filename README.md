# Smart Driver – Sound Design

The vehicle part of our game Smart Driver (one puzzle level + the classic driving mode), re-designed with our own sound.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Emrecan Garip | 230404025 | Emrecan28 | Unity integration, audio mixer & scripting |
| Karahan Yüce | 230404023 | karahanyuce34581903 | Sound design & recording |

## 1. Concept
Smart Driver is a car game made in Unity. For this project we use only its vehicle part: five traffic-jam puzzle levels, where the player slides cars out of a crowded parking area to free the exit, and the classic driving mode, where the player drives on a highway, avoids traffic and collects coins. The goal is to clear the puzzle levels and to drive as far as possible without crashing. All of the audio (engine, tyres, horns, crashes, ambience, UI and music) is designed by our team.

## 2. Genre & Mood
Genre: casual car puzzle + arcade driving.
Mood: fun and energetic; the player should feel the speed of the car through the engine and tyres, and get clear, satisfying feedback for every move, crash and success.

## 3. Core Loop
Puzzle level: look at the jam → move a car → hear the car move / bump → free the exit → win.
Driving mode: start engine → accelerate → change lanes around traffic → collect coins → crash or reach a checkpoint → restart.

## 4. Controls
| Input | Action |
|-------|--------|
| Tap / drag a car | Move a car in the puzzle level |
| Gas / brake buttons or W / S | Accelerate / brake |
| Steer buttons or A / D | Change lanes |
| Horn button / H | Horn |

## 5. Audio Implementation (Unity)
- **Scenes:** 5 puzzle levels (`Gameplayscene` … `Gameplayscene_Level5`) and the classic drive mode. Other worlds (plane / ship) and levels are hidden in this build.
- **Audio Mixer:** `Assets/Resources/SoundDesignMixer.mixer` – Master → Music, SFX, Ambience, UI. `SoundBank.cs` routes every AudioSource to a group.
- **Trigger types (8):** speed, key press / button, collision, distance (near miss), entering an area (puzzle scene), UI click, game state, drag / movement.
- **Layers:** engine = 3 recorded/synth layers + car-specific engine synth underneath; crash = heavy hit + light debris + generated metal/glass.
- **Variation:** random clip (bump, horn), random pitch (crash, brake, slide, bump, near miss), pitch rising on streaks (coin, slide).
- **2D / 3D:** engine layers are 3D mono on the car; music, ambience beds and UI are 2D (beds stereo).
- **Audio files:** WAV, 48 kHz, 16-bit, peak-normalized to −1 dBFS, no silence at the start, loops without fades (ambience loops crossfaded into themselves so there is no click). Raw recordings stay in `Assets/Audio/Recordings`.
- **Scripts:** new `SoundBank.cs`, `Editor/SoundDesignMixerSetup.cs`; changed `DriverAudio.cs`, `Sfx.cs`, `SfxPlayer.cs`, `UIAudioManager.cs`, `MusicPlayerController.cs`, `GameSettings.cs`, `LevelSelectController.cs`, `WinPanelController.cs`, `WorldSwitcher.cs`.

## 6. Sound List

| # | File (Assets/Resources/SoundDesign) | Sound | Category | Trigger | 2D/3D | Mixer Group | Variation | Source |
|---|---|---|---|---|---|---|---|---|
| 1 | sfx_engine_start_01 | Engine start | SFX | Game state (first countdown beep) | 3D mono | SFX | – | Own recording – Karahan Yüce |
| 2 | sfx_engine_loop_low/mid/high_01 | Engine loop (3 layers) | SFX | Speed (continuous) | 3D mono | SFX | Crossfade + pitch by speed | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 3 | foley_tyre_screech_01 | Tyre screech | Foley | Hard brake at speed | 2D | SFX | Volume/pitch by brake & speed | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 4 | foley_brake_squeal_01 | Brake | Foley | Key press / brake button | 2D | SFX | Random pitch, volume by speed | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 5 | sfx_car_horn_01/02 | Horn (Renault Clio 5) | SFX | Key press (H) in drive mode, puzzle level start | 2D | SFX / UI | Random clip + pitch | Own recording – Emrecan Garip |
| 6 | sfx_car_crash_heavy_01 / light_01 | Crash (layered) | SFX | Collision | 2D | SFX | Layers + random pitch | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 7 | sfx_traffic_car_pass_01 | Near miss / passing car | SFX | Distance (near miss) | 2D | SFX | Random pitch | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 8 | sfx_coin_pickup_01 | Coin pickup | SFX | Collision (trigger) | 2D | SFX | Pitch rises on streaks | Own recording – Karahan Yüce |
| 9 | foley_puzzle_car_slide_01 | Puzzle car slide | Foley | Tap / drag a car | 2D | SFX | Random pitch, rises on combos | Own recording – Karahan Yüce |
| 10 | foley_puzzle_car_bump_01-03 | Puzzle car bump | Foley | Collision with blocked car | 2D | SFX | 3 clips + random pitch | Procedural synthesis (Python/numpy) – Emrecan Garip |
| 11 | amb_highway_loop_01 | Highway ambience | Ambience | Game state (drive mode, loop) | 2D stereo | Ambience | Passing cars panned L/R | Procedural synthesis (Python/numpy) – Emrecan Garip (replaced the noisy first recording) |
| 12 | mus_parking_ambient_loop_01 | Soft ambient pad (puzzle levels) | Music | Entering a puzzle level (scene) | 2D stereo | Music | – | Procedural synthesis (Python/numpy) – Emrecan Garip |
| 13 | ui_countdown_beep_01 / go_01 | Countdown | UI | Game state (race start) | 2D | SFX | – | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 14 | ui_button_click_01 | UI click | UI | UI click | 2D | UI | – | Own recording – Karahan Yüce |
| 15 | ui_jingle_win_01 / gameover_01 | Win / game over jingle | UI | Game state | 2D | UI | – | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |
| 16 | mus_drive_loop_01 | Background music | Music | Game state (loop) | 2D stereo | Music | – | Procedural synthesis – `Tools/generate_sounds.py` (written with AI help) – Karahan Yüce |

**Own recordings:** 6 files used in game (team minimum for 2 people: 3). Karahan: #1, #8, #9, #14 (+ the parking ambience recording kept in `Assets/Audio/Recordings`). Emrecan: #5 (two horn takes).

## Credits & Licences
- **Own recordings** (#1, #5, #8, #9, #14) – recorded by the team, our own work.
- **Procedural / code-made sounds** (#2, #3, #4, #6, #7, #10, #11, #12, #13, #15, #16) – generated with our own Python code (`Tools/generate_sounds.py`, and numpy synthesis for #10, #11 and #12), no external samples. The script was written with help from an AI assistant (Claude, Anthropic).
- No third-party sound files are used in the sounds listed above.

## Gameplay Video
[Docs/SmartDriver_SoundDesign_Gameplay.mp4](Docs/SmartDriver_SoundDesign_Gameplay.mp4) – 1 min 48 s: menu, 5 puzzle levels and the drive mode, with all sounds.
