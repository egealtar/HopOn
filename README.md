# Hop On!

A mobile puzzle game made with Unity. Tap the friends out of the crowd and onto the bus of their colour before the time runs out.

It has 30 levels, and the first five teach the game. Every friend wears an animal suit, and each colour is another animal, so the colour is never the only sign. The town changes from noon to evening to night, five levels each.

![Screens of the game](Docs/screens.jpg)

Unity **2022.3.62f2**, URP, portrait, iOS and Android.

## Running it

- **Game:** open `Assets/_Project/Scenes/Game.unity` and press Play.
- **Level editor:** open `Assets/_Project/Scenes/LevelEditor.unity` and press Play.
- **Tests:** Window > General > Test Runner. EditMode checks the rules, the levels, the save and the level editor. PlayMode opens the real game and plays it by pressing its buttons; the whole set takes about 45 minutes.

Set the Game view to a portrait size such as 1080x1920. Progress is saved between runs; **Hop On > Delete Save** starts over from level 1.

## How to play

- A friend can leave only if there is a free path to the top row. Those who cannot leave yet are asleep.
- A friend in the colour of the bus at the stop gets on. Everybody else takes one of the 5 waiting places.
- A bus leaves when its 3 seats are full. Until the next one has pulled in, everybody goes to a waiting place; then the waiting friends of its colour get on.
- A box hides who is in it until there is a way out. Friends leave a burrow one by one, and its sign says how many are still inside.
- The level is lost when all 5 places are taken before the bus is full, or when the time runs out.
- Once per level a loss can be continued, with one more place or 30 more seconds.
- A win gives 3 stars with half of the time left, 2 with a quarter, and 1 below that or after a continued loss.

## Architecture

```
Assets/_Project/Scripts
  Logic/   the rules, in plain C# with no Unity reference
  World/   the 3D board, passengers, buses, camera and moods
  UI/      the screens and haptics
  Audio/   every sound and the music
  Flow/    screen flow, timer, saving and the first lessons
  Data/    level files, the save file and the settings
  Tools/   the level editor
  Tests/   EditMode and PlayMode tests
```

The logic settles every tap at once and reports it through events. The view plays those events back as animations, so two fast taps can never take the same seat. It reports back only what is decided on the screen, such as the moment the next bus stands at the stop.

The screens are in `Game.unity`, and their buttons call `GameFlow` through On Click. The look comes from prefabs, clips and particle effects, not from code. A mood is a sun with a `Mood` component that holds the colours of that time of day.

## Levels

Each level is a JSON file in `Assets/_Project/Data/Levels`:

```json
{
    "timeLimitSeconds": 60,
    "buses": "RBG",
    "cells": [".R.B.", "GRbG.", ".^.B."],
    "burrows": ["RG"]
}
```

- `R B G Y P O` are the six colours. A small letter is a friend in a box.
- `.` is floor, `#` is a hedge and a space is a hole. The first row is the exit side.
- `^ v < >` are burrows, and the arrow points at the cell where the friends come out. `burrows` lists who lives in them, in reading order; the first letter comes out first.

`LevelCatalog.asset` holds the order of the levels.

## Level editor

<img src="Docs/level-editor.jpg" width="320" alt="The level editor">

- Paint the board, boxes and burrows included, resize it, and set the bus order and the time, with undo and redo.
- Every change is checked, and a broken level cannot be saved.
- A solver plays the level with the real rules and tells whether it can be finished.
- **Test** plays the level on the spot, and **Play solution** shows the solver's answer.

## Saving

The save keeps the stars and, for the level in play, the player's moves. Resuming replays them through the same rules. The file is replaced in one step, so a crash never leaves half a save.

## Third-party

- [DOTween](http://dotween.demigiant.com) by Demigiant, free version.
- [Fredoka](https://fonts.google.com/specimen/Fredoka), SIL Open Font License; the license file is next to the font.
- TextMesh Pro and URP, Unity packages.
