# Hotel Doppelganger

A first-person supernatural murder mystery made in Unity 6.

On a late Thursday night at the infamous Hotel Eclipse, master inventor Geno Jones is found in the elevator, nearly cleaved in two. Detective Salem has six suspects in the lobby, and more than one of them may be a monster in disguise. Question them, collect evidence, catch their lies and work out who, or what, they really are. Accuse only when you're certain: one wrong guess and you'll end up like Geno.

Level 1 is playable from start to finish, ending in the reveal of the merman hiding among the guests.

## Team

Fall 2026–2027

| Name | Role |
| --- | --- |
| Torri | Programmer, Technical Director |
| Varunha | 3D/2D Artist and Animator, Music/Sound, Graphic Designer |
| Autumn | 2D Artist, Asset Manager, Music/Sound |
| Yasmina | 2D Artist & Animator |
| Aaron | Environment Design, Modeling, Texturing |
| Laila | Script Writer, Team Lead |
| Lily | Additional Contributor |

## Controls

| Input | Action |
| --- | --- |
| WASD | Walk |
| Shift | Sprint |
| Mouse | Look around |
| Esc or F1 | Settings |
| Left click | Pick up, open or use things. Click again to drop |
| Hold right mouse while holding | Turn the object |
| Scroll while holding | Move it closer or further away |
| J | Journal: inventory and bestiary |
| E or left click | Talk to someone |
| Left click or 1–9 | Pick what to say |
| Space or left click | Skip to the end of a line |
| Tab | Leave a conversation |

Clues and quest items go into the inventory when you drop them. Menus are mouse-only.

## Getting started

1. Install **Unity 6** through Unity Hub.
2. Clone this repository and add the folder in Unity Hub.
3. Open the project. Unity imports the packages it needs, including:
   - **Input System**, for all keyboard and mouse input
   - **AI Navigation**, for NPCs walking around furniture
   - **Universal Render Pipeline**, for the blur behind conversations
4. Open the game scene in `Assets/Hotel_Doppelganger` and press Play.

## How the project is built

Every gameplay script is a component under the **Game** menu in **Add Component**, grouped by area. Inspector fields have plain-English names, and most UI is built from code at runtime, so there are few prefabs to keep in sync.

| Area | Components | What they do |
| --- | --- | --- |
| Player | First Person Controller, Object Grabber, Player Body, Player Dialogue | Movement and look, carrying objects, the visible body, and the conversation log with its camera and portraits |
| NPC | NPC Dialogue, NPC Patrol, NPC Face Player, NPC Follow Player, NPC Drag, NPC Monster Change, NPC Sprite Swap, NPC Model Animator, Overheard Conversation | What each character says, where they walk, how they react to the player, and their monster transformations |
| Puzzle | Clue, Clue Set, Contradiction, Game Condition, Game Trigger, Heat Reaction, Item Theft, Light Flicker | Evidence, catching lies, multi-step conditions, triggers, and the scripted events of Level 1 |
| Interaction | Grabbable, Usable, Item Glow, Object Highlight, Placement Zone | What can be picked up or used, and how it's marked |
| UI | Main Menu, Intro Cutscene, Journal, Detective Thoughts, Game Over, Game Complete, Startup Notice | Menus, settings, the opening cutscene, the journal and bestiary, and the endings |
| Audio | Audio Manager, Character Voices | Music, and each character's talking voice |
| Debug | Chapter Skip | Jumping straight to a chapter for testing |

### Dialogue

Each NPC's lines live in their **NPC Dialogue**:
- **Nodes** are screens linked by Node Id.
- **Event Dialogue** entries stay hidden until an event unlocks them, or answer an item the player presents.
- **More Options** on a line sets who says it, expression and portrait sprites, timed choices and back-to-back lines.

The Level 1 script is written in code and added with menu items on NPC Dialogue's **⋮** menu, so the scene always matches the latest script:

- Add Level 1 Lines
- Add Sardine Tin Lines
- Add Fish Scale Return Lines
- Add Carmela Medicine Confront
- Add Final Sequence Lines
- Add Accusation Lines
- Update Yaroslava And Murray Shortcuts

### Editor tools

| Tool | Where | What it does |
| --- | --- | --- |
| Find Events Pointing Here | Right-click an object in the Hierarchy | Lists every UnityEvent in the scene that does something to it |
| List Expression Sprites | NPC Dialogue's ⋮ menu | Shows every line that swaps in an expression or portrait sprite |
| Use Updated Profiles And Monsters | Journal's ⋮ menu | Brings the suspect profiles and bestiary up to the latest script |
| Fill In Voice Clips From Project | Character Voices' ⋮ menu | Finds clips named like `Helena_Voice` and slots them in |

### Testing

- **Chapter Skip:** turn it on in **Settings → Experimental**. The number keys then jump straight to a chapter, skipping the menu and intro.
- **Tuning pages:** tick **Show Tuning Pages (for testing)** on the Main Menu. Walk speed, gravity, grab reach, talk distance, NPC timings and game speed then appear in Settings.
- **Gizmos:** select an NPC in Play mode to see its route, its NavMesh path and any trip it's on.

## Working on the project

- Paste updated scripts over the existing file rather than adding a second copy. Two scripts with the same class won't compile.
- Keep serialized field names when editing scripts, so values already set in the scene aren't lost.
- New Inspector fields should use `DisplayAs` with a plain-English name, and comments go on the line above.
