# Smart Driver – Sound Design

The vehicle part of our game Smart Driver (one puzzle level + the classic driving mode), re-designed with our own sound.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Emrecan Garip | 230404025 | Emrecan28 | Unity integration, audio mixer & scripting |
| Karahan Yüce | 230404023 | karahanyuce34581903 | Sound design & recording |

## 1. Concept
Smart Driver is a car game made in Unity. For this project we use only its vehicle part: one traffic-jam puzzle level, where the player slides cars out of a crowded parking area to free the exit, and the classic driving mode, where the player drives on a highway, avoids traffic and collects coins. The goal is to clear the puzzle level and to drive as far as possible without crashing. All of the audio (engine, tyres, horns, crashes, ambience, UI and music) is designed by our team.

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

## 5. Audio Plan
- **Audio Mixer groups:** Master → Music, SFX, Ambience, UI. Every AudioSource is routed to one of these groups.
- **2D / 3D:** Car and world sounds are 3D and mono. Music, ambience beds and UI are 2D.
- **Variation:** Random clip, pitch and volume on the horn, crash, coin, puzzle and UI click sounds.
- **Engine:** Idle loop plus low, mid and high layers, crossfaded and pitched by speed.

## 6. Sound List

| # | Sound | Category | Trigger | 2D/3D | Mixer Group | Variation | Source | Licence | Status |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Engine start | SFX | Game state (run start) | 3D | SFX | – | Own recording – Karahan Yüce | Own | Recorded |
| 2 | Engine loop (low/mid/high) | SFX | Speed (continuous) | 3D | SFX | Pitch & crossfade by speed | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 3 | Tyre screech | Foley | Lane change / hard brake | 3D | SFX | Random pitch | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 4 | Brake | Foley | Key press / brake button | 3D | SFX | Random clip | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 5 | Horn | SFX | Key press / horn button | 3D | SFX | Random clip | Own recording – Emrecan Garip | Own | Planned |
| 6 | Crash (light / heavy) | SFX | Collision | 3D | SFX | Clip & volume by impact | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 7 | Passing traffic car | SFX | Distance | 3D | SFX | Doppler, random pitch | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 8 | Coin pickup | SFX | Collision (trigger) | 2D | SFX | Random pitch | Own recording – Karahan Yüce | Own | Recorded |
| 9 | Puzzle car slide | Foley | Drag a car | 3D | SFX | Random clip | Own recording – Karahan Yüce | Own | Recorded |
| 10 | Puzzle car bump | Foley | Collision with blocked car | 3D | SFX | Random pitch | Own recording – Emrecan Garip | Own | Planned |
| 11 | Highway / city ambience | Ambience | Game state (loop) | 2D | Ambience | – | Own recording – Karahan Yüce | Own | Recorded |
| 12 | Parking area ambience | Ambience | Entering the puzzle level | 2D | Ambience | – | Own recording – Karahan Yüce | Own | Recorded |
| 13 | Countdown beeps | UI | Game state | 2D | UI | – | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 14 | UI click / hover | UI | UI click | 2D | UI | Random pitch | Own recording – Karahan Yüce | Own | Recorded |
| 15 | Level win / game over jingle | UI | Game state | 2D | UI | – | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |
| 16 | Background music | Music | Game state (loop) | 2D | Music | – | Created with AI (Karahan Yüce) – script: Tools/generate_sounds.py | Own | Created |

**Own recordings:** 2-person team, minimum 3. Planned: 8 (#1, #5, #8, #9, #10, #11, #12, #14) – Karahan: #1, #8, #9, #11, #12, #14 (recorded); Emrecan: #5, #10 (planned).
**Created with AI (Karahan Yüce):** 8 sounds (#2, #3, #4, #6, #7, #13, #15, #16), made with `Tools/generate_sounds.py`.

## Gameplay Video
Link: TBD (final)
