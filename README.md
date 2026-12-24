# Smart Driver – Sound Design

The vehicle part of our game Smart Driver (five puzzle levels + the driving mode), re-designed with our own sound.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Emrecan Garip | 230404025 | Emrecan28 | Unity integration, audio mixer & scripting |
| Karahan Yüce | 230404023 | karahanyuce34581903 | Sound design & recording |

## 1. Concept
Smart Driver is a car game made in Unity. For this project we use only its vehicle part: five traffic-jam puzzle levels, where the player slides cars out of a crowded parking area to free the exit, and the classic driving mode, where the player drives on a highway, avoids traffic and collects coins. The goal is to clear the puzzle levels and to drive as far as possible without crashing. The audio (engine, tyres, horns, crashes, ambience, UI and music) is designed by our team; every source is listed below.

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
| Swipe | Drive your own car to the finish (puzzle level) |
| Hold = gas, hold the left side = brake (or W / S) | Accelerate / brake |
| Swipe left / right (or A / D) | Change lanes |
| H (keyboard) | Horn |

## 5. Audio Implementation (Unity)
- **Scenes:** 5 puzzle levels (`Gameplayscene` … `Gameplayscene_Level5`) and the classic drive mode. Other worlds (plane / ship) and levels are hidden in this build.
- **Audio Mixer:** `Assets/Resources/SoundDesignMixer.mixer` – Master → Music, SFX, Ambience, UI. `SoundBank.cs` routes every AudioSource to a group.
- **Trigger types (8):** speed, key press / button, collision, distance (near miss), entering an area (puzzle scene), UI click, game state, drag / movement.
- **Layers:** engine = 3 loops made from our real engine recording, following the revs and the gearbox + a car-specific engine synth; crash = heavy hit + light debris + generated metal/glass.
- **Variation:** random clip (slide, bump, horn), random pitch (crash, brake, slide, bump, near miss), pitch rising on streaks (coin, slide).
- **2D / 3D:** world sounds (engine layers, wind, tyres, brake, horn, crash, coin, near miss, puzzle cars) are 3D mono and travel with the car or play from the place of the event; the near miss comes from the side the other car is on. Music, ambience beds, UI and the short start cue of a puzzle level are 2D (beds stereo). The quiet live `EngineSynth` layer is generated in code and is 2D.
- **Audio files:** WAV, 48 kHz, 16-bit, peak-normalized to −1 dBFS, no silence at the start, loops without fades (ambience loops crossfaded into themselves so there is no click). Raw recordings stay in `Assets/Audio/Recordings`.
- **Levels:** every clip has its own playback gain, so the mix keeps headroom (no clipping when engine, music, crash and horn play together).
- **Sound tools:** `Tools/generate_sounds.py` (first versions), `Tools/polish_sounds.py` (final pass: restores the raw recordings, builds engine, crash, bump and passing car), `Tools/import_game_sounds.py` + `Editor/SoundDesignExport.cs` (WAVs of the sounds the game's synth code makes), `Tools/Music/muzik.py` (our songs).
- **Scripts:** new `SoundBank.cs` (also sends any unrouted AudioSource to SFX), `Editor/SoundDesignMixerSetup.cs`, `Editor/SoundDesignExport.cs`; changed `DriverAudio.cs`, `DriverGame.cs`, `EngineSynth.cs`, `EngineLoopSfx.cs`, `PuzzleCarController.cs`, `TopDownStepMove2D.cs`, `Sfx.cs`, `SfxPlayer.cs`, `UIAudioManager.cs`, `MusicPlayerController.cs`, `GameSettings.cs`, `LevelSelectController.cs`, `WinPanelController.cs`, `WorldSwitcher.cs`.

## 6. Sound List

| # | File (Assets/Resources/SoundDesign) | Sound | Category | Trigger | 2D/3D | Mixer Group | Variation | Source |
|---|---|---|---|---|---|---|---|---|
| 1 | sfx_engine_start_01 | Engine start | SFX | Game state (first countdown beep) | 3D mono | SFX | – | Own recording – Karahan Yüce |
| 2 | sfx_engine_loop_low/mid/high_01 | Engine loop (3 layers) | SFX | Speed (continuous) | 3D mono | SFX | Crossfade + pitch by engine revs | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Own engine recording – Karahan Yüce, re-pitched and looped, mixed with procedural synthesis (`Tools/polish_sounds.py`) (AI tool: Claude, see Credits) |
| 3 | foley_tyre_screech_01 | Tyre screech | Foley | Hard brake at speed | 3D mono | SFX | Volume/pitch by brake & speed | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Procedural synthesis – our game's own synth code `Assets/Scripts/Audio/Sfx*.cs`, exported with `Tools/import_game_sounds.py` (AI tool: Claude, see Credits) |
| 4 | foley_brake_squeal_01 | Brake | Foley | Key press / brake button | 3D mono | SFX | Random pitch, volume by speed | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Procedural synthesis – our game's own synth code `Assets/Scripts/Audio/Sfx*.cs`, exported with `Tools/import_game_sounds.py` (AI tool: Claude, see Credits) |
| 5 | sfx_car_horn_01/02 | Horn (Renault Clio 5) | SFX | Key press (H) in drive mode, puzzle level start | 3D mono (drive), 2D (puzzle start) | SFX | Random clip + pitch | Own recording – Emrecan Garip |
| 6 | sfx_car_crash_heavy_01 / light_01 | Crash (layered) | SFX | Collision | 3D mono | SFX | Layers + random pitch | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: crash sound from Pixabay: [Sound Effect - Car Crash](https://pixabay.com/sound-effects/film-special-effects-sound-effect-car-crash-394903/) by u_mgq59j5ayf, mixed with procedural synthesis (`Tools/polish_sounds.py`) (AI tool: Claude, see Credits) |
| 7 | sfx_traffic_car_pass_01 | Near miss / passing car | SFX | Distance (near miss) | 3D mono | SFX | Random pitch | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Own recording (a real car passing, from our highway take) – Karahan Yüce, cleaned and mixed with synthesis (`Tools/polish_sounds.py`) (AI tool: Claude, see Credits) |
| 8 | sfx_coin_pickup_01 | Coin pickup | SFX | Collision (trigger) | 3D mono | SFX | Pitch rises on streaks | Own recording – Karahan Yüce (+ quiet synth bell underneath) |
| 9 | foley_puzzle_car_slide_01/02 | Puzzle car slide | Foley | Tap / drag a car | 3D mono | SFX | 2 clips + random pitch, rises on combos | Own recording – Karahan Yüce |
| 10 | foley_puzzle_car_bump_01-03 | Puzzle car bump | Foley | Collision with blocked car | 3D mono | SFX | 3 clips + random pitch | Procedural synthesis – Emrecan Garip, `Tools/polish_sounds.py` (AI tool: Claude, see Credits) |
| 11 | amb_highway_loop_01 | Highway ambience | Ambience | Game state (drive mode, loop) | 2D stereo | Ambience | Passing cars panned L/R | Procedural synthesis (Python/numpy) – Emrecan Garip (replaced the noisy first recording) |
| 12 | mus_parking_ambient_loop_01 | Soft ambient pad (puzzle levels) | Music | Entering a puzzle level (scene) | 2D stereo | Music | – | Procedural synthesis (Python/numpy) – Emrecan Garip |
| 13 | ui_countdown_beep_01 / go_01 | Countdown | UI | Game state (race start) | 2D | UI | – | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Procedural synthesis – our game's own synth code `Assets/Scripts/Audio/Sfx*.cs`, exported with `Tools/import_game_sounds.py` (AI tool: Claude, see Credits) |
| 14 | ui_button_click_01 | UI click | UI | UI click | 2D | UI | – | Own recording – Karahan Yüce |
| 15 | ui_jingle_win_01 / gameover_01 | Win / game over jingle | UI | Game state | 2D stereo | UI | – | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Procedural synthesis – our game's own synth code `Assets/Scripts/Audio/Sfx*.cs`, exported with `Tools/import_game_sounds.py` (AI tool: Claude, see Credits) |
| 16 | mus_drive_loop_01 | Driving music | Music | Game state (drive mode, loop) | 2D stereo | Music | – | First version: Karahan Yüce (`Tools/generate_sounds.py`). Final version: Our own song, written in code: `Tools/Music/muzik.py` (AI tool: Claude, see Credits) |
| 17 | sfx_wind_loop_01 | Wind | SFX | Speed (continuous) | 3D mono | SFX | Volume + pitch by speed | Procedural synthesis – our game's own synth code `Assets/Scripts/Audio/Sfx*.cs`, exported with `Tools/import_game_sounds.py` (AI tool: Claude, see Credits) |
| 18 | sfx_turbo_blowoff_01 | Turbo blow-off (turbo cars) | SFX | Key press (gas released) | 3D mono | SFX | Random pitch | Procedural synthesis – our game's own synth code `Assets/Scripts/Audio/Sfx*.cs`, exported with `Tools/import_game_sounds.py` (AI tool: Claude, see Credits) |
| 19 | mus_menu_loop_01 | Menu music | Music | Game state (menu and level map, loop) | 2D stereo | Music | – | Our own song, written in code: `Tools/Music/muzik.py` (AI tool: Claude, see Credits) |
| 20 | generated at runtime (`Sfx*.cs`, `EngineSynth.cs`) | Small extras: puzzle car arriving, wall hit, whoosh, combo pop, road-clear notes, star, celebration, brake rub, crash detail, car-specific engine synth | SFX | Movement, collision, game state, speed | 3D wall hit, pop, brake rub, crash detail; others 2D | SFX | Several takes + random pitch, notes rise on combos | Procedural synthesis in C#, no audio files (AI tool: Claude, see Credits) |

`amb_parking_loop_01` (cleaned parking ambience recording) is kept in the folder but is not played in the final game.

**Own recordings:** used in 7 rows of the list (team minimum for 2 people: 3). Karahan: #1, #2, #7, #8, #9, #14 (+ the parking ambience recording kept in `Assets/Audio/Recordings`). Emrecan: #5 (two horn takes).

## Credits & Licences
- **Own recordings** (#1, #2, #5, #7, #8, #9, #14) – recorded by the team, our own work.
- **Third-party sample** (#6) – the crash sound comes from Pixabay (https://pixabay.com): [Sound Effect - Car Crash](https://pixabay.com/sound-effects/film-special-effects-sound-effect-car-crash-394903/) by u_mgq59j5ayf, Pixabay Content License (free to use). Original file: `Assets/Audio/ThirdParty/sfx_car_crash_pixabay_394903.mp3`.
- **Procedural / code-made sounds** (#3, #4, #10–#13, #15–#20) – made with code, no external samples.
- **AI tool:** Claude (Anthropic) helped write the code that makes the procedural sounds and the songs, and the Python scripts that clean our own recordings (noise removal, cutting, EQ).

### AI prompts
Our messages were in Turkish; these are translated excerpts.

| Sounds | Prompt |
|---|---|
| Game synth sounds: #3, #4, #13, #15, #17, #18, #20 | "The sounds should not feel AI-made from top to bottom. (…) The sounds in every part of the game: from the tyre sound of the car to the buzz of the plane, they should be very professional, very clear, very crisp, very clean." |
| Songs: #16, #19 | "I downloaded the menu music from a free website, it is a bit like Mario music. Listen to it and produce it yourself, so that we have our own licensed product." |
| Final pass: #1, #2, #5–#10, #14 | "Clean up the sounds so that they sound much better; look at the assignment requirements." and "Change them if needed, some of them are quite ugly." |
| Highway ambience and parking pad (#11, #12) and the first versions in `Tools/generate_sounds.py` | The original messages were not saved, so they are not quoted here. What the code was made to do: a soft highway bed with cars passing left and right, a very quiet ambient pad for the puzzle levels, and first versions of the engine, tyre, brake, crash, passing car, countdown, jingles and driving music. |

## Gameplay Video
[Docs/SmartDriver_SoundDesign_Gameplay.mp4](Docs/SmartDriver_SoundDesign_Gameplay.mp4) – 2 min 15 s, 1080x1920, recorded in the phone view: menu, three puzzle levels (two wins, one loss) and two runs in the drive mode, with all sounds.
