# Taskbar Cat

A little pixel cat that lives on your Windows taskbar. It walks, runs, sits, sleeps, jumps, plays and stretches. You can pick it up with the mouse and drop it.

**The cat is not included.** You add pictures of your own cat, then build the app. That takes one command and needs no installs.

## Ready-made example

Want to try it without building? Download [ready-made/OrangeCat.zip](ready-made/OrangeCat.zip), unzip it and double-click `TaskbarCat.exe`. It is an orange cat with the basic poses and a meow when you click it.

## What you need

- Windows 10 or 11
- One picture: a sprite sheet of your cat (see below)

## Quick start

1. Download this folder (green **Code** button, then **Download ZIP**) and unzip it.
2. Put your sprite sheet in the `art` folder and name it `sheet.png` or `sheet.jpg`.
3. Open PowerShell in the folder and run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   ```

4. Double-click `TaskbarCat.exe`.

Windows may show "Windows protected your PC" the first time, because the app is not signed. Click **More info**, then **Run anyway**. You built it yourself from this code.

## Using it

- **Click** the cat: it plays. If it is asleep, it wakes and stretches.
- **Drag** the cat: it hangs from your cursor and falls when you let go.
- **Right-click** the cat: Chase cursor, Sound, Sleep, Quit.
- The cat only shows while the PC is **plugged in**. On battery it hides. A desktop PC counts as plugged in.

## The sprite sheet (required)

One picture with **8 rows**, 4 cats in each row, on a flat **magenta (#FF00FF)** background. Every cat faces **right**. The cats must not touch each other.

| Row | What the cat does |
| --- | --- |
| 1 | Idle: sitting, small changes (blink, ear) |
| 2 | Walking |
| 3 | Running |
| 4 | Sitting, looking around |
| 5 | Sleeping, curled up |
| 6 | Jumping: leap, in the air, landing crouch (3 or 4 cats) |
| 7 | Playing: sitting and batting with a paw |
| 8 | Stretching |

A prompt that works in an image generator such as Gemini. Attach one clear photo of your cat:

> Using the attached photo of my cat, draw a pixel-art sprite sheet of this exact cat. 8 rows, 4 poses in each row, all facing right, side view. Row 1: sitting idle. Row 2: walking. Row 3: running. Row 4: sitting and looking around. Row 5: sleeping curled up. Row 6: jumping. Row 7: sitting and batting with one paw. Row 8: stretching. Same cat, same size and same colours in every pose. Black outline. Flat solid magenta #FF00FF background with nothing else: no floor, no shadows, no text, no grid lines. Leave clear space between the poses so none of them touch.

If a row comes out wrong, ask for the sheet again. It often takes a few tries.

## Extras (all optional)

Add any of these to the `art` folder and build again.

| File | What it adds |
| --- | --- |
| `held.png` / `held.jpg` | Poses of the cat held up by the scruff, in one row on magenta. Shown while you drag it. |
| `annoyed.png` / `annoyed.jpg` | The same, but annoyed. Shown after you hold it for 6 seconds. |
| `walk.png` | A smoother walk cut from a video (see below). |
| `loaf.png` | The cat loafing, cut from a video (see below). |
| `purr.wav` | A sound that loops while it loafs. |
| `click.wav` | A sound it makes when you click it, for example a meow. |
| `settings.txt` | Numbers to tune size and speed. The file explains each one. |

### A smoother walk or a loaf, from a video

Separate pictures of a walk rarely match each other. A video does, because it keeps the same cat from frame to frame.

1. Make one picture: a single pose of your cat (standing for the walk, loafing for the loaf) in the middle of a 1280x720 magenta #FF00FF picture.
2. Give it to a video generator. A prompt that works for the walk:

   > Animate this exact attached image. The pixel-art cat walks in place on the spot, like on an invisible treadmill, side view, facing right, staying in the centre of the frame at exactly the same size the whole time. A natural, relaxed, slow four-legged walk. Same pixel-art style, same colours, same cat. The background stays flat solid magenta #FF00FF with nothing else: no floor, no shadow, no text. The camera is locked: no zoom, no pan.

   For the loaf, say instead that the cat stays lying in the same place, breathes gently and blinks slowly.
3. Save the video's frames as pictures:

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\video-frames.ps1 -Video C:\full\path\walk.mp4 -Out C:\full\path\frames -Fps 24
   ```

4. Build the strip tool once, then run it:

   ```powershell
   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /out:tools\MakeStrip.exe /r:System.Drawing.dll tools\MakeStrip.cs
   ```

   ```powershell
   tools\MakeStrip.exe C:\full\path\frames art\walk.png 3
   ```

   For a loaf, the loop is longer and the strip should be half size:

   ```powershell
   tools\MakeStrip.exe C:\full\path\frames art\loaf.png 3 x 90 200 2
   ```

5. The tool prints how many frames the strip has. Put that number in `art\settings.txt` (`walk_frames=` or `loaf_frames=`).
6. If the paws slide on the ground while walking, change `walk_step` in `art\settings.txt`.

To keep the sound of a video as `purr.wav`:

```powershell
powershell -ExecutionPolicy Bypass -File tools\video-sound.ps1 -Video C:\full\path\loaf.mp4 -OutDir C:\full\path\art -Name purr.wav
```

To turn an mp3 into a WAV the app can play:

```powershell
powershell -ExecutionPolicy Bypass -File tools\sound-to-wav.ps1 -In C:\full\path\meow.mp3 -OutDir C:\full\path\art -Name click.wav
```

## How it works

One C# file, `TaskbarCat.cs`, built with the compiler that ships with Windows. The pictures are placed inside the exe when you build. The app cuts each cat out of the magenta background by itself, so the poses do not need to sit on an exact grid.
