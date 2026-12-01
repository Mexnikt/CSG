# CSG: Multiplayer Card Strategy Game

A 1v1 online strategy game built in Unity. Players build up an army by playing cards onto a 15x15 3D board, give move orders to their troops, and watch the turn resolve simultaneously. Units fight automatically based on range and line of sight. Enemies hidden in the fog of war are never even sent to your machine.

> **Status:** work in progress. Core multiplayer, card, board, turn and combat systems are playable. A win condition and deck building are still to come.

<!-- Add a GIF or screenshot here, e.g. ![Gameplay](Docs/gameplay.gif) -->

## Features

### Online multiplayer
- Host / client play over **Unity Relay**, with no port forwarding. Players connect with a short join code.
- Lobby flow: host creates a lobby, copies the code, the client joins, and the host starts the match once both players are connected.
- **Server-authoritative** design: the host validates every action. Clients only send requests.
- Disconnect and forfeit handling: leaving a match, or dropping out, gives the win to the opponent and shows a result screen.
- Fading loading screen that covers every scene transition.

### Cards and hand
- Data-driven cards using `ScriptableObject`s: class (S to D), type (Troop, Building, Action), cost, stats, spawn rules and prefab.
- Per-player decks, shuffled and drawn on the host, with a reshuffling discard pile.
- **Hidden information:** your hand is sent only to you. The opponent sees only counts (hand, deck, discard, points).
- Hand UI with a fanned layout, hover lift, neighbour spreading, staggered draw animation and class-colored card frames.

### Board and fog of war
- 15x15 tile board with tile states: unknown (black), visible (white), highlighted (yellow).
- Each unit reveals its **sight range** in every direction. The first two rows on each side are always visible.
- Real fog of war: the host uses Netcode's per-client object visibility, so units in the dark do not exist on the enemy's machine.
- Spawn rules per card: first two rows only, any visible tile, or near a friendly unit.

### Turn system and orders
- Planning phase with a timer and a Ready button, then a resolution phase, then the next turn with income (draw and points).
- Click a unit, then a tile, to issue a move order. An **arched arrow** shows where the unit will go.
- Orders stay private on the host. Each player only receives their own.
- Simultaneous movement resolution with conflict handling (same-tile and swap collisions).
- Pathfinding on the host (8 directions, around obstacles). Flying and teleporting movement types.

### Automatic combat
- Units that moved only scout. Units that stayed still auto-attack enemies in range and in sight.
- Target locking: a unit keeps attacking its first target while it stays valid.
- Attack and move cooldowns (`turnsToAttack`, `turnsToMove`), defence-based damage, and simultaneous damage resolution.
- Targeting restricted by mobility type (ground, flying, teleporting).

### Visuals
- Spawn, attack, hit and death animations, driven by synced state and played locally.
- Health bars with a draining damage trail, floating damage numbers, and projectile tracers.
- Strategy camera with panning, zoom, rotation, inertia and a per-player perspective (player 2 views from the opposite side).
- CRT post-processing effect on the game menu and result screens.

## Tech stack

| Area | Technology |
|---|---|
| Engine | Unity (TODO: version, e.g. 6000.x) with URP |
| Networking | Netcode for GameObjects (NGO 2.x) |
| Matchmaking | Unity Multiplayer Services (Lobby + Relay) |
| UI | uGUI, TextMeshPro, MPUIKit |
| Input | Unity Input System |
| Language | C# |

## Architecture overview

```
ConnectionManager   session, Relay, lobby events, scene loading
GameFlow            forfeit, disconnect, game over
TurnManager         phases, timer, ready state, per-turn income
CardManager         decks, hands, points, play validation (host)
BoardManager        units, orders, movement, combat, visibility (host)
BoardView / BoardUnit   client-side board painting and unit visuals
HandUI / UnitCommandUI  card selection and unit orders (client)
```

Key design decisions:

- **Host owns the game state.** Clients send requests (`play card`, `set order`, `ready`), and the host validates them and applies the result.
- **Cards are identified by index and instance ID,** never by object reference, so they can be sent over the network.
- **Visuals are separate from logic.** The host simulates plain C# state, and clients animate from synced values (`NetworkVariable`s) and combat events.
- **Information is protected on the server,** not just hidden in the UI: private hands use targeted RPCs, orders are returned only to their owner, and fogged units are hidden per client.

## Getting started

### Requirements
- Unity (TODO: version) with the Universal Render Pipeline
- A Unity account and a project linked to **Unity Cloud**, with **Relay** and **Lobby** enabled

### Run it
1. Clone the repository and open it in Unity.
2. Link the project in **Edit > Project Settings > Services**.
3. Add both scenes (`MainMenu`, `Game`) to the build settings.
4. Open the `MainMenu` scene and press Play.

### Test multiplayer in one project
1. Open **Window > Multiplayer Play Mode** and add a second player.
2. In one editor, press **Play > Host** and copy the code.
3. In the other, press **Play > Client**, enter the code and join.
4. The host presses **Start**.

## How to play

1. **Play a card:** click a card in your hand, then click a visible tile. You need enough points.
2. **Order a unit:** click one of your units, then click a destination. Delete, Backspace or X cancels the order.
3. **End the turn:** press Ready, or wait for the timer. Both players ready ends the turn early.
4. **Resolution:** units move, then stationary units attack. Health, deaths and new fog update at the end.
5. **Menu:** ESC opens the in-game menu. Leaving a running match counts as a forfeit.

## Roadmap

- [ ] Win condition (destroy the enemy base)
- [ ] Deck selection and deck building with server-side validation
- [ ] Action cards with real targeting and effects
- [ ] Reconnect support
- [ ] Settings menu
- [ ] Sound and visual effects pass
- [ ] Remembered ("explored") tiles

## Screenshots

<!-- Replace with your own images -->
| Lobby | Board and hand | Combat |
|---|---|---|
| ![Lobby](Docs/lobby.png) | ![Board](Docs/board.png) | ![Combat](Docs/combat.png) |

## Credits

- Developer: TODO your name
- Third-party: MPUIKit, TextMeshPro, Netcode for GameObjects (Unity)
- Card art and models: TODO list sources and licenses

## License

TODO: choose a license (for example MIT), or state that all rights are reserved.
