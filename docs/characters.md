# Characters

Without characters, people are capsules. There are two ways to change that.

## From a folder, for example with Mixamo

1. Make a folder with two folders in it:

   ```
   Assets/Characters/
     Models/        the characters
     Animations/    the animations
   ```

2. From [Mixamo](https://www.mixamo.com), download the characters as **FBX for Unity** in **T-pose**, and the animations as **FBX for Unity**.
3. In **Setup > People**, choose the folder that holds both, and press **Make characters**.

This sets up the import, the materials, the Animator Controller and the prefabs. **Idle** and **Walk** are needed. All other animations are optional; without one, people stand still for that activity.

The file name tells what an animation is for:

| Word in the file name | Used for |
|---|---|
| idle, walk, run | Moving |
| sit | Benches and chairs |
| talk, listen, wave | Conversations and greeting |
| phone, call, photo, drink, eat | Activities |
| scared, hide, cheer | Events |
| look, wait, buy, work | Places |

## Finished prefabs

Drag your own prefabs into the **Characters** list on the People page. The pivot must be at the feet, and the character must face forward (Z).

To use your own Animator Controller with characters from a folder, put it in **Own animator** before you press **Make characters**. The controller receives:

| Parameter | |
|---|---|
| `Speed` (float) | Metres per second. The only one that is needed. |
| `Offset` (float) | A random number from 0 to 1, so that people do not move in step |
| `Sit`, `Talk`, `Phone`, `Greet`, ... (bool) | On while someone does it. The names are those in your activities, places and events. |

## Names that say more

- *Female*, *woman* or *girl* in the name makes a character a woman. She gets a fitting name, and speaks that way.
- A character named after a kind of person is used for that kind: `Male_Senior`, `Female_Office`, `Female_Student`.
- Characters with separate materials for their clothes (*top*, *shirt*, *pant*, ...) get them in different colours.

## Kinds of people

Each kind is a **Mind**: what these people need, what they want, what they can do, how fast they walk, how often they go out with friends, and when they sleep. Open them at the bottom of the People page, or press **New kind of person** to start with a copy.

People plan by themselves. If someone is hungry and has no money, he gets cash first, then buys food, then looks for a bench. You only describe the single activities:

- what must be true before (`HasMoney`)
- what is true afterwards (`HasFood`)
- where it is done, and for how long
- which animation and which prop belong to it

**Window > OneCity > NPC Mind** shows, while the game runs, what someone needs, wants and plans.
