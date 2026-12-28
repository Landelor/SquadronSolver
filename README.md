# SquadronSolver

A Dalamud plugin for Final Fantasy XIV that recommends which four Grand Company squadron recruits to send on a mission, and which trainings to run first.

It is advisory and read-only: it never trains, deploys or clicks anything for you.

## Install

1. In game, open `/xlsettings` → **Experimental** → **Custom Plugin Repositories**.
2. Add this URL and save:

   ```
   https://raw.githubusercontent.com/Landelor/plugin-repo/main/pluginmaster.json
   ```

3. Open `/xlplugins`, search for **SquadronSolver** and install it.

## Use

The window opens and closes with the game's **Squadron Missions** window. You can also type `/squad` to open or close it anywhere.

1. **Roster tab:** in your Grand Company barracks, open the Squadron menu once, then press **Import roster**. This also imports squadron attributes and, where it can be determined, the training cap. Everything can be edited by hand.
2. **Mission tab:** enter the mission's level, physical/mental/tactical requirements and affinity. **Read selected mission** fills in the level only.
3. Press **Solve**.

The result shows the team, the trainings in order, the projected stats and any shortfall.

The **Load one-drill example** and **Load level-up example** buttons fill the form with sample data, so you can try the plugin outside the barracks.

## Limitations

- Mission requirements and affinity are not read from the game.
- Recruit chemistry is not imported and can't be entered in the window, so plans for your own roster ignore chemistry bonuses.
- Plans use at most three trainings. Finding no plan does not prove a mission is impossible.
- Two training policies are offered, **Bounded growth** (default) and **Website worker**. Both are provisional and not confirmed against the live game.

## Development

| Project | Contents |
|---|---|
| `SquadronSolver.Core` | Solver and embedded game data, with no Dalamud dependency |
| `SquadronSolver.Cli` | Command-line runner, self-tests and example inputs |
| `SquadronSolver.Dalamud` | The plugin: UI and game data readers |

You need the .NET 10 SDK. Building the plugin also needs a Dalamud install (XIVLauncher), or `DALAMUD_HOME` pointing at one.

```sh
# Run the solver self-tests
dotnet run --project SquadronSolver.Cli -- --self-test

# Solve a JSON input
dotnet run --project SquadronSolver.Cli -- SquadronSolver.Cli/examples/one-drill.json

# Build the plugin
dotnet build SquadronSolver.Dalamud -c Release
```

## Releasing

1. Bump `<Version>` in `SquadronSolver.Dalamud/SquadronSolver.Dalamud.csproj` and commit.
2. Tag the commit with the same four-part version (for example `git tag -a 1.4.1.0`) and push the branch and tag.

The [release workflow](.github/workflows/release.yml) builds the plugin, publishes the release and updates [Landelor/plugin-repo](https://github.com/Landelor/plugin-repo).

## License

[AGPL-3.0](LICENSE)
