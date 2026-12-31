# Use your own content

OneCity has no fixed look. The city, the characters, the animations, the sounds and the words can all be your own, and you can mix them with ready-made ones. Start with what you have and replace the rest later.

| Your own | Where |
|---|---|
| [City](#city) | Setup > Start |
| [Characters](#characters) | Setup > People |
| [Animations](#animations) | Your Animator Controller |
| [Things people carry](#things-people-carry) | Activities and events |
| [Shops and places](#shops-and-places) | Setup > Places |
| [Sounds](#sounds) | Setup > Sound |
| [Words](#words) | Setup > Speech |

## Folders

Arrange your project as you like. OneCity stays in `Packages`, so nothing of it gets between your files. For example:

```
Assets/
  Art/
    City/
    Characters/        your character prefabs
    Animations/        your clips and Animator Controllers
  Audio/
    City/              your sounds
  OneCity/
    MyCity/            settings that the Setup window makes for the scene "MyCity"
```

You can move the settings folder too. Move it as a whole, inside the Unity editor.

Only one feature asks for certain folders: the **Make characters** button needs `Models` and `Animations` next to each other. You do not need it when you have finished prefabs.

## City

Any city made of meshes works: modelled by hand, bought or built from a kit. It needs surfaces to walk on, separate from the road by material, by object name or by a raised kerb.

1. Open **What is what** on the Start page.
2. Tell each material what it is: footpath, road, or road with footpath.
3. Press **Set up my city**.

If everything in your city shares one material, name the objects (*footpath*, *road*) or give them their own layers, and set those in the **Auto Footpath** component.

If you want full control, draw the paths yourself: select the **Path Network** and edit it in the Scene view.

## Characters

Make a prefab of each character:

- The pivot is on the ground, between the feet.
- The character faces forward, along the blue Z axis.
- It has an **Animator** with your Animator Controller.
- It has no movement script and no Nav Mesh Agent, because OneCity moves it.

Then drag the prefabs into **Characters** on the People page. Humanoid and generic rigs both work.

Names help here as well: *Female* in the name makes the character a woman, and `Male_Senior` or `Female_Office` is used for that kind of person.

## Animations

Your Animator Controller only needs what you want to show.

**Needed**

| Parameter | Type | |
|---|---|---|
| `Speed` | Float | Metres per second. Use it to blend idle, walk and run. |

**Optional**

| Parameter | Type | On while the person |
|---|---|---|
| `Sit` | Bool | sits on a bench or chair |
| `Talk`, `Listen` | Bool | is in a conversation |
| `Greet` | Bool | greets the player |
| `Phone`, `Call`, `Photo` | Bool | uses the phone |
| `Eat`, `Drink` | Bool | eats or drinks |
| `Look`, `Buy`, `Wait` | Bool | is at a shop, a stall or a bus stop |
| `Work` | Bool | works |
| `Scared`, `Hide`, `Cheer` | Bool | reacts to an event |
| `Offset` | Float | Set once, from 0 to 1. Use it as cycle offset, so that people do not move in step. |

If a parameter is missing, that activity is simply done without an animation.

Walk and run should be made **in place**. Root motion is switched off.

**A new animation of your own**, for example for dancing:

1. Add a bool `Dance` to your Animator Controller, with a transition to the clip and back.
2. Write `Dance` in the **Animation** field of an activity, a kind of place or an event response.

No code is needed.

## Things people carry

Umbrellas, cups, phones and bags are ordinary prefabs. Make your own with the **Carried Prop** component, which says how it is held, and put it in the activity or event that uses it.

## Shops and places

- Any object can be a place. Select it and press **Use selected** on the Places page.
- **New kind of place** makes your own kind, with its opening hours, workers and animation.
- If your shop has a real inside, add a **Place Inside**. See [Places and shops](places-and-shops.md).

## Sounds

Put your sounds in one folder, choose it on the Sound page, and press **Use the sounds in this folder**. The names tell what each one is for:

```
footstep_01.wav   footstep_02.wav   footstep_run_01.wav
crowd.wav         city_day.wav      night.wav
rain.wav          explosion.wav     festival.wav
man_hello.wav     woman_hello.wav   woman_scream.wav
```

If your files have other names, put them into the **Crowd Sounds** asset by hand. See [Sound](sound.md).

## Words

Everything that people say is in the **Speech Lines** asset: change it, translate it, or make a new one. To answer with your own dialogue system or an AI, see [The player, talking and AI](player-and-talking.md).

## Your own activities and events

- **NPC Action**: something people can do, with what it needs and what it leads to. Add it to a kind of person.
- **Crowd Event**: something that happens in your game, such as a parade or a power cut, and how people react.

Both are assets, from **Create > OneCity**.

## Check it

The **Check** page of the Setup window tells you what is missing and names characters that are too heavy. Then press Play, and open **Window > OneCity > NPC Mind** to see what someone is doing and why.
