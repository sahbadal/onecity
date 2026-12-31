# OneCity

**Bring a Unity city to life.** Open your city scene, press one button, and people move in: they walk the footpaths, go to work, eat, shop, meet friends, run from danger and talk to the player.

![Unity 6.3+](https://img.shields.io/badge/Unity-6.3%2B-black?logo=unity) ![URP](https://img.shields.io/badge/pipeline-URP-blue) ![Licence: MIT](https://img.shields.io/badge/licence-MIT-green)

https://github.com/user-attachments/assets/20f0980e-e816-4074-92b1-3ccab0f31d3b

No NavMesh, no waypoints to place by hand and no code needed to start. Everything that people do can be changed in one window, and your game can take over any part of it.

## What you get

| | |
|---|---|
| **Footpaths from your city** | Reads your roads and footpaths and makes the paths, crossings and entrances. Works when road and footpath are one mesh, too. |
| **People with a life** | Everybody has a name, a home, a daily rhythm and perhaps a job. They get hungry, tired or bored, and plan what to do about it (GOAP). |
| **Kinds of people** | Office workers, students, tourists and seniors, or your own. They walk alone or with friends. |
| **Shops and cafés** | People go in, look around, stand in line, pay, sit down, and come out with what they bought. |
| **Events** | Rain, an explosion, a festival or your own. Some run, some hide, some put up an umbrella, some come to look. |
| **They notice the player** | They look, greet, step aside, and complain when you run into them. More each time. |
| **Talking** | Ask someone where they are going. The answer comes from what that person is really doing. An AI can be plugged in. |
| **Sound** | Footsteps, crowd, city by day and night. Drop in your own recordings; the file names tell what they are for. |
| **A crowd that follows the player** | Life is where the player is. Everybody else goes on unseen and costs almost nothing. |
| **Your characters** | Put Mixamo files in a folder and press a button, or use finished prefabs with your own Animator Controller. |
| **Everything can be your own** | City, characters, animations, sounds, words, activities and events. [How it works](docs/use-your-own.md) |

![People on a street corner in a low poly city](docs/images/street.png)

## Requirements

- Unity **6.3 LTS** (6000.3) or newer
- **Universal Render Pipeline**

## Install

OneCity is two packages. In Unity, open **Window > Package Management > Package Manager**, press **+ > Install package from git URL**, and add them **in this order**:

1. ```
   https://github.com/sahbadal/onecity.git?path=/Packages/com.sahbadal.onecity.core#v1.0.0
   ```
2. ```
   https://github.com/sahbadal/onecity.git?path=/Packages/com.sahbadal.onecity.npc#v1.0.0
   ```

Git must be installed on your computer.

## Your first city

1. Open your city scene.
2. Open **Window > OneCity > Setup**.
3. On the **Start** page, press **Set up my city**.
4. Press **Play**.

People are simple capsules until you give them characters. That takes two minutes: see [Characters](docs/characters.md).

Your city itself is not changed. **Take OneCity out of this scene**, on the same page, removes everything again. If something looks wrong, the **Check** page finds common problems and fixes many of them with a button.

## Guide

| | |
|---|---|
| [Getting started](docs/getting-started.md) | Setting up a city, the footpaths, the size of the crowd, the clock |
| [Characters](docs/characters.md) | Mixamo, your own prefabs, your own Animator Controller, kinds of people |
| [Use your own content](docs/use-your-own.md) | Your own city, characters, animations, sounds and words, and how to arrange the folders |
| [Places and shops](docs/places-and-shops.md) | Benches, shops, jobs, and shops that people can walk around in |
| [Events](docs/events.md) | Rain, danger and festivals, from the editor or from code |
| [The player, talking and AI](docs/player-and-talking.md) | Making people react to your player, conversations, connecting an AI |
| [Sound](docs/sound.md) | Using your own recordings |
| [Performance and VR](docs/performance-and-vr.md) | What is drawn, limits per device, tips |

## Use it from code

```csharp
using OneCity.Npc;
using UnityEngine;

public sealed class Bomb : MonoBehaviour
{
    [SerializeField] private PedestrianSystem _people;

    private void OnCollisionEnter(Collision collision)
    {
        // Everybody within 25 metres reacts for 6 seconds.
        _people.Alarm(transform.position, 25f, 6f);
    }
}
```

## Good to know

- Tested in the Editor on Windows. The code and the drawing limits are made for Meta Quest as well, but it has **not been tested on a headset yet**. Reports are welcome.
- One player per scene. Split screen and network play are not supported.
- The ready-made lines that people say are in Hinglish. They are one asset, and you can replace them with any language.
- No characters, animations or recordings are included, because their licences do not allow passing them on.

## Roadmap

- **Traffic**: vehicles that share the city with the people
- **Birds**

## Repository

| Path | |
|---|---|
| `Packages/com.sahbadal.onecity.core` | City clock, population and footpaths. Shared by all OneCity packages. |
| `Packages/com.sahbadal.onecity.npc` | The people. |
| `Assets` | Scenes for developing and testing. Not part of the packages. |

To work on OneCity itself, clone the repository, open it with the Unity version in `ProjectSettings/ProjectVersion.txt`, and run **Window > General > Test Runner > EditMode > Run All**. Try things out in the scenes from **Tools > OneCity Dev**. Commits follow [Conventional Commits](https://www.conventionalcommits.org).

Found a bug or have an idea? [Open an issue](https://github.com/sahbadal/onecity/issues).

## Licence

[MIT](LICENSE.md). Free for personal and commercial projects.
