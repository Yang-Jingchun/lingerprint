# Lingerprint

An interactive globe that shows how 4 words moved between languages: orange, silk, coffee and shampoo. Drag a word along its route. At each stop, the spelling, the pronunciation, the date and the scene change.

Made in Unity 6 (6000.3.6f1) by Jason Yang, ArtCenter College of Design, 2026.

## Play

**[Play Lingerprint in the browser](https://yang-jingchun.github.io/lingerprint/)**

It needs a computer with a mouse. The first load is about 90 MB, because the scenes are made of numbered images.

1. Drag the globe to turn it.
2. Drag a word along the purple line. The word waits for a moment at each stop.
3. Turn the sound on to hear each pronunciation.

## Scripts

The scripts are in the [`Scripts`](Scripts) folder. The web version is in [`docs`](docs).

| File | What it does |
| --- | --- |
| `TravelerMove.cs` | Moves a word along its stops when you drag it, and makes it wait at each stop |
| `TravelerWordController.cs` | Plays the pronunciation at each stop |
| `PathProgressController.cs` | Chooses the word image between 2 stops |
| `BackgroundController.cs` | Chooses the scene image between 2 stops |
| `PathRevealController.cs`, `LineController.cs` | Draw the route and show the part near the word |
| `WaypointLabelController.cs` | Shows the date and place |
| `WordHover.cs`, `WordDisplayController.cs`, `WordGroupVisibility.cs` | Word size, and hiding the other words during a drag |

These are the scripts for the words, the route and the scenes. They are here to read, not to run on their own: the Unity project also uses an interaction kit and other scripts that are not in this repository.

The painted scenes for coffee and shampoo and the voices were made with AI tools (Higgsfield and ElevenLabs).
