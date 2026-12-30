# The player, talking and AI

## Your player

Put two components on the object that moves with your player. In VR, that is an object that follows the headset on the ground.

| Component | |
|---|---|
| **Crowd Obstacle** | People walk around the player, look, greet, and complain when they are run into |
| **Player Talk** | The player can talk with people |

**Set up my city** adds them if it finds your player: an object with the tag *Player*, a Character Controller, or the main camera.

People are solid for a player with a Character Controller or a Rigidbody. Switch it off with **Solid People** on the People page.

## Talking

Player Talk reads no keys, so it works with every kind of input. Call it from your own:

```csharp
using OneCity.Npc;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class TalkKeys : MonoBehaviour
{
    [SerializeField] private PlayerTalk _talk;

    private void Update()
    {
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (_talk.IsTalking)
                _talk.End();
            else
                _talk.Begin();          // the nearest person in front of the player
        }
        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            _talk.Ask(0);               // the first of _talk.Questions
    }
}
```

`_talk.Nearest` is the person that `Begin` would talk to, for a "press E" hint. `_talk.Say("where are you going?")` takes free text and finds the question that fits.

## What people say

All lines are in one asset, **Speech Lines**, on the **Speech** page. Each line has a topic, and a condition:

| Topic | When | Text |
|---|---|---|
| HowAreYou | Hunger | I am starving! |
| HowAreYou | Rain, !Working | Wet, thank you. |
| WhereAreYouGoing | Going To Work | To {job}. I am late. |

The most exact line wins. In **When** you can use the names of your own events, places, needs, activities and kinds of people. `{name}`, `{friend}`, `{job}` and `{time}` are filled in. `{he|she}` gives the first word for men and the second for women.

The ready-made lines are in Hinglish. Replace them with any language you like.

To show the words in your own way, switch off **Shows Speech** and use the event `PedestrianSystem.Said`.

## Connect an AI

Give the people a voice of your own. OneCity tells it who is speaking and what is going on; you return the answer.

```csharp
using System;
using OneCity.Npc;
using UnityEngine;

public sealed class AiVoice : MonoBehaviour, INpcVoice
{
    [SerializeField] private PedestrianSystem _people;

    private void Start() => _people.Voice = this;

    public async void Answer(NpcQuestion question, Action<string> reply)
    {
        string prompt = $"You are this person: {question.Situation}\n"
            + $"So far: {string.Join("\n", question.History)}\n"
            + $"Answer in one short sentence: {question.Text}";
        try
        {
            reply(await AskYourModel(prompt));
        }
        catch (Exception)
        {
            reply(null);    // the person gives the usual answer instead
        }
    }

    private System.Threading.Tasks.Task<string> AskYourModel(string prompt) => throw new NotImplementedException();
}
```

`reply` may be called from any thread. If it takes longer than 12 seconds, the person gives the usual answer. Never put the key of a paid service into a build; send requests through your own server.

## Events for your game

| `PedestrianSystem` | Raised when |
|---|---|
| `PlayerGreeted` | someone greets the player |
| `Said` | someone says something |
| `Bumped` | the player has run into someone, with how often lately |
