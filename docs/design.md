# Blood & Sand: design

A RimWorld 1.7 mod where settlements host arenas. Your pawns fight bouts and tournaments for loot, reputation and renown, or get kidnapped and forced to fight in a captor's arena. Core game only is required; Royalty, Ideology, Biotech and Anomaly add content when present.

References: Oblivion's Arena (rank ladder, one-on-one bouts), Bannerlord tournaments (always-on local arenas, announced big tournaments, team brackets), existing RimWorld arena mods (check what they do before building).

Status: idea capture, 2026-12-13. Items marked *later* are agreed but not yet designed.

## Arenas

1. Empire, tribe and pirate settlements can have an arena; some, not all. You can build your own later.
2. Each faction type gets its own arena style; capitals get bigger ones. *Later.*
3. Any arena offers bouts most of the time. Large tournaments at capitals are announced by events.

## Bouts

1. **Formats:** 1v1, several v 1, several v several, and v animals.
2. **Length:** a single round, or a multi-round tournament. Rewards scale with rounds, difficulty and opponent rank.
3. **Opting in:** you see the rewards (reputation, weapons, armor, items) before you join, then choose which pawn enters.
4. **Teams:** you pick your pawns up to the team limit; AI pawns fill the open slots.
5. **Winning:** the opponent must be downed, not killed.
6. **Between rounds** of a tournament, wounds heal fully.
7. **Your pawn in a bout** stays part of your colony. You can watch, or control the pawn yourself.

## The loser's fate

1. The host decides whether the loser lives or dies.
2. The winner can execute, release or enslave the loser regardless. Going against the host angers them (drawbacks *later*).
3. At AI-hosted arenas, if the winner's choice matches the host's wish, the host's best doctors rush in and tend both fighters.

## Rankings

Three ladders: global, faction-wide and per settlement.

## Renown

Pawns can become world-renowned and feared. On a battlefield, during combat only: enemies get a large mood debuff, allies a large mood buff.

## AI teammates

Winning rounds alongside an AI pawn builds goodwill with its faction and a relationship with that pawn. High enough, the pawn may convert to your ideoligion or offer to join.

## Event tournaments

Long tournaments announced by events end with a ceremony for the winner: an extreme mood boost (30+ days) and one random gift offered by the host: a spouse, a slave, or a masterpiece artwork commemorating the win. In team formats every surviving pawn gets an offer.

## Forced fights

1. Events, raids and merchants can kidnap your pawns and enslave them as gladiators in the captor's home arena.
2. They fight as many rounds as the captor wants, until release or death. They remain your colonists (see Bouts 7).
3. **Raid kidnaps:** if raiders down enough of your pawns, they may carry some off to enslave as gladiators.
4. **Total defeat:** if a raid downs every colonist, the raiders capture them all, take them to their arena and heal them there. Instead of the game ending, the colony fights in the arena for its survival.
   - The home map stays as it was; looters may come by and take things meanwhile.
   - Winning can earn freedom, but the host decides; it may demand more fights first.
   - On a loss the host chooses: execute them, or keep them fighting in its arena until death.
5. **Event:** the Empire demands a pawn. Bribe them, hand over a prisoner, or they take a pawn by force (very small goodwill loss; they don't care about you).

## DLC

| DLC | Adds |
|---|---|
| Royalty | Empire arenas, the Empire demand event |
| Ideology | An arena precept, plus either a bonus for the raider ideoligion or a new gladiator ideoligion |
| Biotech | Gladiator breeding with special traits only obtainable this way |
| Anomaly | Cultists teleport one of your pawns straight into an arena |

## Open questions

- Is an arena bout fought on the settlement's map (a visit, like a caravan arrival) or a generated arena map?
- What "control them yourself" means for a pawn held captive: drafted on a map you don't own?
- The drawbacks for defying the host.- Arena styles per faction type and capital.
- Multiplayer: bouts on a separate map must stay deterministic and synced.
