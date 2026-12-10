# Extensions

- `hero.Log` / `hero.LogDebug` write only to the UMM log, prefixed with the bro name (`ModName/BroName` in a multi-bro mod); `hero.LogWarning` / `hero.LogError` go through `BMLogger` with the bro's mod and name filled in; pass `ex` when one is in scope.
- Copy the vanilla hero component's serialized fields onto the bro before calling `SetupCustomHero()`: it destroys that component, then reads the parameters.
