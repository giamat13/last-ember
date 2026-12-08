# Learn Ember question bank

The in-game study screen loads `Assets/_Game/Data/Resources/learn-ember.json` with
`Resources.Load<TextAsset>("learn-ember")`. Keep the filename and the top-level
`version` and `topics` fields.

## Add a topic

Copy one object from the `topics` array and give it a unique `id`. Set:
- `title`: short heading shown in the topic list
- `subtitle`: the skill or math idea being practised
- `symbol`: a one-character marker for the list
- `questions`: an array of questions

## Add a question

Each question needs a unique, stable `id` and these fields:
- `prompt`: the full game-themed question, including all measurements and assumptions
- `answer`: the numeric answer
- `unit`: the unit shown beside the answer box (use an empty string for a unitless result)
- `tolerance`: optional numeric rounding tolerance (defaults to 0.05)
- `hint`: a clue that helps without giving the answer
- `explanation`: the worked calculation shown after a correct answer or after two attempts

Questions currently use numeric answers. Use dot decimals in JSON and include units and the value of π in prompts when needed.
Completed question IDs are stored locally in PlayerPrefs. Keep IDs stable when editing wording so progress is preserved.
