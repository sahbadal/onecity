# Events

An event is something that happens in the city, and what people do about it.

## Ready-made

**Setup > Events > Add rain, explosion and festival** puts three in your scene. While the game runs, start and stop them on the same page.

## What people do

Each event has a list of responses with a share. With 55, 20 and 25, about half of the people do the first thing.

| Behaviour | |
|---|---|
| Carry On | Goes on, perhaps faster or with an umbrella |
| Run Away | Runs from the middle of the event |
| Stop Here | Steps aside and stops, to hide, watch or cheer |
| Take Shelter | Goes to the nearest place with a roof |
| Gather | Comes to the event and stands around it |
| Go Home | Leaves |

An event can also bring extra people, make an area more or less popular, hand out props, play a sound, and start by the city clock, such as a market every day from 17 to 21.

The effects are yours: put your rain, fire or stage in the **Effect** field of the City Event. It is switched on while the event lasts.

## From code

```csharp
using OneCity.Npc;
using UnityEngine;

public sealed class Weather : MonoBehaviour
{
    [SerializeField] private CityEvent _rain;
    [SerializeField] private CityEvent _explosion;

    public void StartRain() => _rain.StartEvent();
    public void StopRain() => _rain.StopEvent();
    public void Explode(Vector3 position) => _explosion.StartEventAt(position);
}
```

Without a City Event in the scene, use `PedestrianSystem.StartEvent(crowdEvent, position)`. For a quick scare, `PedestrianSystem.Alarm(position, radius, seconds)` is enough.
