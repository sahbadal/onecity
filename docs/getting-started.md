# Getting started

Everything is in one window: **Window > OneCity > Setup**. It has a page for each subject, and every setting is on one of them.

## Set up a city

1. Open your city scene and the Setup window.
2. On the **Start** page, open **What is what**. It lists the materials of your scene and what they were taken for: footpath, road, or road with footpath. Correct what is wrong. **Show** selects the objects.
3. Choose what you want: goals, benches and shops, events, talking, sound.
4. Press **Set up my city**.

Names help. Materials and objects with *sidewalk*, *footpath*, *road*, *street* or *asphalt* in the name are recognised by themselves. If your roads have the footpath built in, the raised edges become the footpath.

The settings are saved in `Assets/OneCity/<scene name>`, so each city has its own.

After an update of OneCity, press **Complete my city**. It adds what is new and keeps what you changed.

## Correct the footpaths

Select the **Path Network** in the scene to see and edit the paths in the Scene view. What you change by hand stays when you press **Make the footpaths again**.

Use the **Check** page if something is off, for example when the network falls into separate parts.

## How many people

On the **Crowd** page:

| Setting | |
|---|---|
| Quiet, Normal, Busy, Packed | A good number for the size of your city |
| At the busiest time | The number itself |
| Activity By Hour | How many of them are out at each time of day |
| Max Pedestrians | A hard limit, whatever else asks for more |
| Around the player | How many are kept near the player, and how close together |
| Add a busy or quiet area | A box in which there are more or fewer people, all day or at certain hours |

## The clock

A city day takes 24 real minutes at first. Change it on the Crowd page, or from code:

```csharp
CityClock clock = CityWorld.Active.Clock;   // using OneCity.Core;
clock.SetHour(18f);
clock.Speed = 2f;
clock.HourChanged += hour => Debug.Log($"It is {hour} o'clock");
```

## Large cities

If your city is built larger than life, people look small in it. Compare them with a door or a bench, and choose a size on the **People** page.
