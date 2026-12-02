# Hexlane

A 1v1 multiplayer game in Unity URP that mixes over-the-shoulder action with tower defense: you fight the other player directly while building towers and unit spawners along two lanes. **In development.**

**Design, art and tech art:** Tal Ermolenko. **Code:** written by Claude (Anthropic) from my design documents and specifications; I test it in the editor and make small edits.

▶ Project page with a live 3D view of the Mage: [talartcraft.com/work/hexlane](https://talartcraft.com/work/hexlane/)

## Design
The design documents are in [`Docs/`](Docs) (Hebrew):
- Core loop, economy, movement (stamina, sprint, slide, prone, dash with i-frames)
- Classes: Sniper, Mage, Assassin, each with two abilities and an ultimate
- Buildings on sockets that spawn AI units (lane soldiers, siege golem, jungle scouts, bodyguards)
- Game feel, combat rules, and a utility-AI opponent for 1-vs-bot and playtesting

## Project state
- Scenes: Bootstrap, MainMenu, Lobby, Game
- Host/client session and match flow (Unity Netcode), Input System actions, layers and collision matrix
- Data-driven characters (ScriptableObjects) and editor scripts that rebuild UI and content from data
- Character art (the Mage: model, rig, 38 animations) is in progress in Maya and not imported yet

## Requirements
Unity 6 (URP). Open the project and run `Assets/_Project/Scenes/Bootstrap.unity`.
