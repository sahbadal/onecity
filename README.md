# OneCity

Living-city tools for Unity: NPCs first, then vehicles and birds.
Built for Meta Quest and PC from one codebase.

> Early development. Nothing here is ready for production yet.

## Requirements

- Unity 6.3 LTS (6000.3)
- Universal Render Pipeline

## Repository layout

| Path | Purpose |
|---|---|
| `Packages/com.sahbadal.onecity.core` | Shared base used by every OneCity package |
| `Packages/com.sahbadal.onecity.npc` | Pedestrians |
| `Assets` | Development and demo scenes only, never shipped in a package |

## Working on it

1. Install Git with Git LFS, and the Unity version in `ProjectSettings/ProjectVersion.txt`.
2. Clone the repository and open the folder from Unity Hub.
3. Run **Window > General > Test Runner > EditMode > Run All**. Everything should be green.

Commits follow [Conventional Commits](https://www.conventionalcommits.org).
