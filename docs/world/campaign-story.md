# Campaign story: "The Long Dry"

For the campaign sim lane (triggers) and the cinematics lane (scenes). World background is in
`world-bible.md`, leaders in `factions.md`, the leader lines the game draws at random in
`Assets/Game/Data/Resources/campaign-text.json`.

## Who the player is

The player is the field commander of their chosen power. Their own leader gives them orders and speaks
to them in story scenes; rival leaders speak to them through the diplomacy screen. That is why every
quote in `campaign-text.json` is a leader talking to "you".

How the quote keys are meant to be used (from the speaking leader's point of view):

| Key | When |
|---|---|
| `greet` | The player opens the diplomacy screen with this leader. |
| `trade` | A trade with this leader is agreed. |
| `pact` | A pact with this leader is made. |
| `betray` | The player breaks a pact with this leader. |
| `war` | This leader attacks the player, or declares against them. |
| `win` | This leader's side beats the player's in a battle. |
| `lose` | The player's side beats this leader's in a battle. |
| `taunt` | Before a battle between the two, or when this leader is well ahead. |

## Scene format

Each scene is 5 to 8 lines for a cinematics agent. Line kinds:
- `CARD:` text shown on a title card over a still or slow pan. Present tense, short.
- `OWN:` the player's own leader speaks. One variant per faction is given; play the one that matches.
- `RIVAL:` a rival leader speaks. Use the named rival when the trigger names one; otherwise draw a line
  from that leader's quote key shown in brackets.
- `SHOT:` a direction for the camera, not shown as text.

Placeholders: `{territory}` is the territory's name from `campaign-text.json`, `{rival}` is the rival
leader's name, `{faction}` is the player's faction name.

## The arc

**Act I, Dry Season (beats 1-4).** Four powers march on the middle of the Dry because a door was found
under the glass. The player wins ground, learns to deal and learns that deals break. Theme: everyone
thinks they are the only one who is being reasonable.

**Act II, The Rail Comes (beats 5-8).** The war becomes real. Ground is lost and taken back. A capital
falls. The player comes close to losing everything. On the edge of the Glass Hollow, the glass is
humming. Theme: what each power will do when it is losing.

**Act III, What's Under the Glass (beats 9-10 and the endings).** The player takes the Hollow and learns
that the First Landing's engine is still running and is the reason the Dry is dry. The last rivals
fight harder for it, not less. Theme: the thing everyone wanted is the thing that hurt them all.

## The ten beats

### Beat 1: The Middle Calls
**Trigger:** campaign start, after the faction is picked. Act I.

```
SHOT: slow pan across the continent map, dust blowing over the four corners.
CARD: 312 years after the First Landing. The wells are going salt.
CARD: Three years ago, a survey crew cut through the glass at the centre of the Dry and found a door.
CARD: One man came back. He said it was still drinking. Then he died.
OWN (compact):  "Every power on Caldera is marching for that door. We will get there first, and we will get there lawfully."
OWN (saints):   "The Ninth Engine is under that glass, child. I have waited my whole life. Do not make me wait longer."
OWN (kin):      "Everybody wants the middle. Good. Wanting is expensive. Let's be the ones they pay."
OWN (dominion): "The Company owns that door by charter. Go and collect it. Bring receipts."
CARD: Take ground. Hold it. Reach the Glass Hollow.
```

### Beat 2: First Claim
**Trigger:** the player wins their first territory. Act I.

```
SHOT: the player's banner rising over {territory}, the dust settling.
CARD: {territory} is yours.
OWN (compact):  "Write it in the ledger and post a marshal. Ground is not taken until it is kept."
OWN (saints):   "Walk the ruins before you walk on. Anything with a stencil on it comes home."
OWN (kin):      "Nice. Now find out what it's worth and who'll pay for it back."
OWN (dominion): "Survey it, fence it, invoice it. In that order."
RIVAL [taunt]:  the nearest rival leader, one line.
CARD: Held territories pay you between battles and help you in the next one.
```

### Beat 3: Terms
**Trigger:** the player makes their first pact or first trade with any leader. Act I.

```
SHOT: two banners side by side on a table; a cup of water set between them.
CARD: Out here, a deal is sealed over water. Both sides drink from one cup.
RIVAL [pact or trade]: the leader the deal was made with.
OWN (compact):  "Good. Now keep it. We are known for that, and it is worth more than the deal."
OWN (saints):   "A joint is only as true as both sides. Watch theirs. Oil ours."
OWN (kin):      "Lovely. Remember, a pact is just a trade that takes longer."
OWN (dominion): "File it. Note the exit clauses. There are always exit clauses."
CARD: Leaders remember what you did. All of it.
```

### Beat 4: The Poured Cup
**Trigger:** the first broken pact in the campaign, by anyone. If the player broke it, use variant A;
if a rival broke a pact with the player, variant B. Act I ends here.

```
SHOT: a cup of water poured slowly into the sand. The sand drinks it.
CARD: On Caldera, pouring water into the sand is how you start a feud.
A) RIVAL [betray]: the leader the player betrayed.
B) RIVAL: the leader who broke it, one line from their [war].
OWN (compact):  A) "You gave our word away. I will carry that, but do not make me carry it twice."  B) "Then the record is clear, and so is our conscience."
OWN (saints):   A) "That was a crack in the casting. Cracks spread."  B) "They have shaken loose. We will gather the pieces."
OWN (kin):      A) "Well, that's done. Hope it paid well."  B) "Ha. I'd have done the same. Earlier, though."
OWN (dominion): A) "Regrettable. Make sure it was profitable."  B) "Default. Send the collections department. Send all of it."
CARD: The Dry is not big enough for trust and thirst both.
```

### Beat 5: Lost Ground
**Trigger:** the player loses a territory for the first time. Act II begins.

```
SHOT: the player's banner coming down over {territory}; another banner going up.
CARD: {territory} has fallen to {rival}.
RIVAL [win]: {rival}.
OWN (compact):  "We lost a town. We did not lose the claim to it. Go and get it back."
OWN (saints):   "Patience, child. Ground that was taken can be taken again. That is the whole of history."
OWN (kin):      "It's only ground. It'll still be there next week. So will we."
OWN (dominion): "Unacceptable. Recover the asset. I will take the cost from your share."
CARD: A territory can be retaken. A capital is harder.
```

### Beat 6: The Capital Falls
**Trigger:** the player takes a rival's capital territory. Act II.

```
SHOT: the rival's hall burning at night; a crowd at the well in the square, waiting to see who you are.
CARD: {territory}, seat of {rival}, is yours.
RIVAL [lose]: {rival}, from somewhere else.
CARD: The people at the well are watching how you treat them.
OWN (compact):  "Water at every door, theirs included. That is how we hold a capital. Not with guns."
OWN (saints):   "Find their machines and mend them. Then they will understand who we are."
OWN (kin):      "Sell them their own water back. Cheap, mind. We want them liking us."
OWN (dominion): "New customers. Open the company store before the smoke clears."
CARD: Take every rival capital, or hold eighteen territories, and the Dry is yours.
```

### Beat 7: Down to the Well
**Trigger:** the player is nearly wiped out: they hold only their capital, or 3 territories or fewer
after having held 6 or more. Plays once. Act II.

```
SHOT: the player's capital at dusk; one lamp in the window of the hall; riders on the ridge.
CARD: Everything else is gone. This is the last well.
RIVAL [taunt]: the strongest rival leader.
OWN (compact):  "I signed the Compact's last charter at a well like this one. We are not done. Get up."
OWN (saints):   "Engines have stopped before. Every one of them started again. Hold."
OWN (kin):      "Right. Herd's in, gates are shut, nobody's paying anyone. Now we fight like we mean it."
OWN (dominion): "The Board has asked whether to sell. I told them we are not a seller. Prove me right."
CARD: Win the next battle and the others will remember why they feared you.
```

### Beat 8: The Humming Glass
**Trigger:** the player first holds a territory that borders the Glass Hollow (`t12`), or first
attacks it. Act II ends here.

```
SHOT: night, the green glass of the Hollow; a low hum; dust lifting off the glass in a slow spiral.
CARD: The Glass Hollow. The ground here melted three hundred years ago and never cooled in anyone's memory.
CARD: At night it hums. The scouts say it is louder than last year.
OWN (compact):  "Whatever is under there, it will have rules. We will find them before anyone else breaks them."
OWN (saints):   "Listen. That is breathing. She is not dead, she is not dead, she is not dead."
OWN (kin):      "Herd won't go near it. That's the first time in my life they've been scared of water."
OWN (dominion): "Company property, three hundred years overdue. Take it."
RIVAL [war]: every rival leader who borders t12, one line each, cut together.
```

### Beat 9: Still Drinking
**Trigger:** the player wins the battle for the Glass Hollow (`t12`) for the first time. This is the
discovery. Act III begins.

```
SHOT: a shaft cut through the glass; lamps going down a stair; a vast dark hall; a single brass dial.
CARD: Under the glass: Reservoir Engine One, the First Landing's great water engine. It is running.
CARD: The dial reads FULL. It has read full for two hundred and sixty years. The engine is still drinking.
CARD: It pulls water from the sky and pushes it into rock too deep to reach. That is where the rain went. That is the Long Dry.
OWN (compact):  "Three hundred years of thirst, and it was a machine nobody switched off. Seal this room. Nobody touches the valves until there is law for it."
OWN (saints):   "The Ninth. Oh, child. She was never sleeping. She was working. She has been working this whole time."
OWN (kin):      "There's a sea down here. A whole sea. And I've been selling cups."
OWN (dominion): "The largest single asset on Caldera. And it has been running at a loss for three centuries."
CARD: Whoever holds the Hollow holds the valves. Every rival now knows it.
```

Suggestion for the campaign sim lane (not binding): from this beat, every AI leader values `t12` above
any capital, pacts with the holder of `t12` are harder to make, and `t12`'s special could become "the
valves" (a battle bonus for its holder).

### Beat 10: Last Rider
**Trigger:** only one rival faction is left with any territory, or the player holds 15 territories,
whichever comes first. Act III.

```
SHOT: the continent map, most of it in the player's colour; one rival corner left; storm clouds over it.
CARD: One rival is left, and they know what is under the glass.
RIVAL [war]: the last rival leader.
RIVAL: the last rival leader, one more line, from their [taunt].
OWN (compact):  "Finish it fairly. When this is over, I want to be able to look the next generation in the eye."
OWN (saints):   "When this is done, she can rest from her work, and so can we."
OWN (kin):      "Last push. Then we find out what a world with water costs."
OWN (dominion): "Close the account. The Board is waiting to vote."
CARD: Take their capital, or hold eighteen territories.
```

## Endings

Each ending plays when the player wins the campaign with that faction. Each is a short scene of 6 to 8
lines and ends on a card naming what happened to the Dry. They disagree with each other on purpose.

### Compact ending: The Cup Law

```
SHOT: the valve house, lamplit; Tamsin Hollis reading a new charter aloud to a crowd from all four powers.
CARD: The Compact holds the Hollow. Hollis does not open the valves, and she does not leave them alone.
OWN (compact): "The engine stops drinking today. The tanks open by the cup, by meter, and the meter is posted in every square."
CARD: She has the engine slowed by hand, one turn of the wheel per year, so the land below the basin does not flood.
OWN (compact): "Anyone may read the meter. Anyone may drink. Nobody may own it. That is the whole of the law."
CARD: The first rain falls over Patience Well eleven years later. It lasts four minutes.
CARD: Hollis is there for it. She takes her hat off. That is all.
```

### Saints ending: The Waking

```
SHOT: Ottoline Spar walking down the stair alone, a lamp and a wrench; the hall full of quiet Saints behind her.
CARD: The Saints hold the Hollow. The Keeper goes down to the engine she has prayed for all her life.
OWN (saints): "She has only ever been told to take in. Nobody taught her to give back. I will teach her."
CARD: Spar works for nine days. On the tenth, the engine runs backwards. Mist comes out of the glass.
CARD: Rain falls on Hullfield. People stand in it with their mouths open. Rust on every hull turns dark.
OWN (saints): "There, child. She is awake. Mind her. She will need oiling every season."
CARD: Spar never comes back up. The Saints say she is still down there, keeping the engine. Nobody has checked.
```

### Kin ending: Open Water

```
SHOT: Mags Tallow on a hookback at the edge of the Hollow; behind her, riders at every valve wheel.
CARD: The Kin hold the Hollow. Mags Tallow asks her riders one question: "All of them?" They nod.
OWN (kin): "Open the lot. Every valve. Don't meter it, don't bless it, don't sell it. Let it walk."
CARD: Water comes up through the glass for a month. The old riverbeds run for the first time in three hundred years.
CARD: The Dominion's rail through the middle washes out in a week. Nobody rebuilds it.
OWN (kin): "Well. I've ruined the water trade for good. Worst deal I ever made. Best one, too."
CARD: The herds drink anywhere now. The Kin still move. Now it is because they want to.
```

### Dominion ending: Under Management

```
SHOT: Augustin Felk in the valve house with a ledger; brass meters fitted to every pipe; a clock above the door.
CARD: The Dominion holds the Hollow. Felk has the valves fitted with meters before the guns are cold.
OWN (dominion): "We open it to a schedule. Every town is connected. Every town pays. Nobody who pays goes thirsty."
CARD: Pipes reach every territory within ten years. Water is cheap, clean and on time. The bill comes monthly.
CARD: A surveyor asks whether the engine should be stopped so the rain can come back.
OWN (dominion): "And give it away for free? Rain is a competitor. Leave the engine running."
CARD: The Long Dry continued. It was, after all, very well run.
```

## Notes for the cinematics lane

- Every scene should work as stills with slow camera moves and title cards; no lip sync is needed.
- The leader portraits are in `factions.md` ("Look"). In a scene, a speaking leader appears as their
  portrait in a frame at the side, with the line in a caption under it.
- Recurring images: the cup of water set between two banners (deals), water poured into sand (feuds),
  the green glass of the Hollow (the secret), the brass dial reading FULL (the reveal). Reuse them; they
  give the campaign a visual memory.
- Beat 9 is the only scene that should go underground. Keep everything else on the surface and in
  daylight or dusk, so the descent feels like a change.
