# Performance and VR

## What is drawn

People are plain data. Only those near the player get a body:

| | |
|---|---|
| Near | Fully animated, with shadows |
| Farther away | Simpler shape, no shadow, legs move less often |
| Out of view or too far | Not drawn, but their day goes on |

The limits are on the **Devices** page, separately for PC and for Meta Quest and phones. The build target decides which ones are used. With **Keep Frame Rate**, less of the crowd is drawn while the game is too slow.

## Meta Quest

There are buttons for Quest 2 and for Quest 3 and 3S. These limits are careful guesses: **they have not been measured on a headset yet.** Start there, look at the frame rate, and adjust.

- Give the headset your own rig. OneCity needs no VR SDK.
- Put **Crowd Obstacle** and **Player Talk** on an object that follows the head on the ground.
- Speech bubbles are objects in the scene, so they work in VR.
- Call Player Talk from your controller buttons.

## If it is slow

1. Lower **Max Full Detail** first. Animated characters cost the most.
2. Use characters with fewer triangles. The Check page names the heavy ones.
3. Give characters one material instead of many.
4. Shorten **Visible Distance**.

## Buildings with colliders

New people arrive out of sight. If your buildings have colliders, that also means behind a building, and the crowd fills up faster in narrow streets.
