# Balance check

Plays whole matches without Unity, using the game's own simulation code, with made-up players of different skill. It needs the
Unity editor the project uses, because it borrows Unity's compiler. Results go to `/tmp/dino-balance` (or `DINO_BALANCE`).

- `./csc.sh people People.cs`, then `./run.sh people 300 0 soldier Easy,Normal,Hard`: 300 matches a level for every kind of player.
  Use `raptor` in place of `soldier` to play the raptor, `Lesson` as a level for the first match, `only=new_player` for one kind,
  `random` for the random arena, and settings such as `raptorCount=6` at the end.
- `./csc.sh fp Fingerprint.cs`, then `./run.sh fp`: 200 AI matches a map. Changes that shouldn't alter AI matches must keep
  `76d6d955a2b2a17d` for the fallen base and `a3ba44b10c6bd659` for the random arena.

The first match of version 0.2 is `Lesson` with `teamSize=3 eggCount=7 raptorCount=3 rounds=1`. Over 300 matches from seed 0, a new
soldier player wins 77% of the time and an average one 91%. As the raptor it is 71% and 84%.
