# Changelog

## [Unreleased]

### Added

- Pedestrians that follow footpaths, avoid each other, Crowd Obstacles, and small objects on the footpath.
- Crowd size follows the City World population. People arrive and leave through entrances or out of sight.
- Places: people sit on benches, queue at stalls, look at shops and wait at bus stops, within opening hours.
- Find Places creates them from object names.
- Crowd Zones make any area busier or quieter, all day or at set hours.
- Minds: people have needs, choose goals and plan chains of actions (GOAP) to reach them.
- NPC Mind window shows one person's needs, goal, plan and history.
- Smoother walking: speed and facing always change gradually.
- Residents: people have a name, a home, a day rhythm and possibly a job, and come back every day.
- Places can have workers. They open when the first worker arrives and close when the last one leaves.
- Conversations: people who meet may stop at the edge of the footpath and talk in small groups.
- Crowd Alarm: people run away from danger or watch it from a distance, then carry on.
- People look at the player and greet someone who comes close. `PlayerGreeted` lets a dialogue system take over.
- Hurry makes everybody faster and less talkative, for example in the rain.
- Character Maker: turns a folder of characters and animations into ready pedestrians.
- Only people near the player are drawn. The nearest ones are fully animated, those further away more cheaply, and everybody else goes on unseen.
- Separate drawing limits for PC and for Meta Quest and phones, chosen by the build target.
- Keeps the frame rate: less of the crowd is drawn while the game is too slow.
- Crowd Events: rain, an explosion, a festival or your own. For each one you set how many people carry on, run away, stop, take shelter, gather or go home.
- People can hold things such as umbrellas, and shops, offices and bus stops give shelter.
- Activities: people eat, drink, shop, take photos, make calls and look at their phones, also while walking. They carry what they bought.
- NPC Actions can have props and can be done while walking, so new activities need no code.
- Setup window: sets up a whole city with one button, holds every setting, and finds and fixes problems.
- Roads that have their footpaths built in work too: the part above the kerb becomes footpath.
- Kinds of people: office workers, students, tourists and seniors, or your own, with their own pace, goals, day, characters and number of friends.
- Friends and families walk together, wait for each other and chat.
- The same character wears clothes in different colours.
- People size, for cities that are built larger than life.
- Events can bring extra people, make an area more or less popular, and follow the city clock every day.
- Your own Animator Controller or finished prefabs can be used for characters.
- Talk with people: they stop, turn to the player and answer questions about themselves, from what they really do, need and see. Player Talk works with keys, buttons and VR controllers.
- Speech Lines hold everything that people say, in any language, with different words for men and women. People also say something in passing and when something happens.
- `INpcVoice` lets an AI answer for the people. It receives a description of the person and the moment.
- Women and men have fitting names, and characters named after a kind of person, such as `Male_Senior`, are used for that kind.
- People go into shops, cafés and restaurants and come out with what they bought.
- Place Inside: a shop with a real inside. People walk in, look at shelves, stand in line, pay, sit down and leave, and a worker stands behind the counter. The Setup window can add an open shop or café as an example.
- New activities: eating in a café, getting coffee or takeaway, drinking or using the phone on a bench, and jogging. 'Complete my city' adds them to cities that were set up before.
- People are solid: they keep apart from each other, and the player cannot walk through them.
- People notice when the player runs into them, runs past too close or stands in their way. They stagger, look and complain, and get angrier each time. `Bumped` tells your game.
- Sound: footsteps, voices, the murmur of the crowd, the city by day and night, and a sound for each event. The Setup window makes simple ones at once and uses your own recordings by their file names, all equally loud.
- The crowd follows the player: wherever the player is, people are around, and they come and go out of sight.

### Changed

- The crowd spreads more evenly. People mostly walk to places not too far away, and corners made of many short paths no longer attract them.
- Smoother in a busy street: people brake later, do not turn round suddenly, new characters are prepared in advance, and legs at a middle distance move more often.
- People see everybody ahead of them, guess where they will be and drift early to the freest line, so they rarely stop for groups and lamp posts.
- Cities start with fewer people. The four crowd levels are closer to a real street.
