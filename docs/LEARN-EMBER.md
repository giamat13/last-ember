# Learn Ember question bank

The in-game study screen is opened by game events, not by a player hotkey. Automatic learning is configured in Settings:
- Turn the feature on or off
- Choose the topics that are allowed to appear
- Set the learning/game balance (default: 80% learning)
- Toggle `ALLOW_CALC` to show or hide the scientific calculator during a question (off by default)

The optional calculator supports arithmetic, parentheses, powers, square roots, `pi`, `e`, trigonometric functions (degrees), logarithms, absolute value and exponentials. Its `USE` key transfers the calculated value into the answer field.

The data file is `Assets/_Game/Data/Resources/learn-ember.json`, loaded with
`Resources.Load<TextAsset>("learn-ember")`. It contains topic metadata and links to existing game cues/events, not a short list of fixed questions.

## Add a topic

Copy a topic object from the `topics` array and give it a unique `id`. Set:
- `title`: short heading shown in the lesson screen and Settings
- `subtitle`: the skill or math idea being practised
- `symbol`: a short marker for the topic list
- `generator`: one of the generator families below
- `cues`: names from `CueType` that should trigger this topic
- `events`: gameplay event tags such as `FireLit`, `ItemCrafted`, `RecipeLearned`, `ItemCollected`, `InventoryChanged`, `NewDay`, `NightStarted`, `StructureBuilt`, `StructureChanged`, or `Skill:Hands`

All topics are selected by default on a fresh profile. A player can turn any topic off in Settings.

## Question generators

Each trigger asks the generator for a fresh question. The current generator families are:
- `circles`: circumference, area, diameter and scaling of fire-light circles
- `cylinders`: curved surface area, total surface area and volume of sticks/shafts
- `containers`: cylinder and cone volume and cone surface area
- `percentages`: spoilage, growth and percentage-of-total problems
- `statistics`: randomized averages, medians and relative frequency
- `equations`: resource division, simple equations and linear growth
- `literature`: multiple-choice English literature (now *A Retrieved Reformation* by O. Henry, Jimmy Valentine). The player types the number (1-4) of the right option; options are shuffled each time. Add a new story with more variants in `Literature()`.

Every time one of these generators runs, it chooses a pattern and random measurements. Thus a topic can produce many different exercises without storing each question in JSON.

To add a new subject, add its metadata to the JSON and connect it to an existing generator. To add a completely new kind of mathematical question, add one generator family in `LearnEmberQuestionGenerator.cs`.

## Trigger pacing

The learning/game slider is the chance that a matching game event becomes a lesson. A short cooldown also prevents a chain of events from opening several lessons immediately. The default is deliberately learning-heavy (80% chance) while still leaving space for uninterrupted play.

Question progress is stored locally by topic. Keep topic IDs stable when editing the bank so that Settings and progress remain attached to the same topic.
