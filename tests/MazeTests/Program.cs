using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Labirinto.Combat;
using Labirinto.Maze;

// Uso: dotnet run --project tests/MazeTests -- [quantidade de seeds]
int seeds = args.Length > 0 ? int.Parse(args[0]) : 100;
var config = new MazeConfig();
int[] bosses = { 0, 1, 2, 3 };
var failures = new List<string>();

void Check(bool condition, string message)
{
    if (!condition) failures.Add(message);
}

var fingerprints = new HashSet<ulong>();
var watch = Stopwatch.StartNew();
long loops = 0, deadEnds = 0;
for (int seed = 0; seed < seeds; seed++)
{
    // Quantidade de bosses ativos varia de 4 até 0, como numa partida.
    var active = bosses.Skip(seed % 5).ToArray();
    try
    {
        var layout = MazeGenerator.Generate(config, (ulong)seed, active);
        var report = MazeValidator.Validate(layout);
        Check(report.IsValid, $"seed {seed}: {string.Join("; ", report.Errors)}");
        Check(layout.Rooms.Skip(1).Select(r => r.BossId).SequenceEqual(active), $"seed {seed}: arenas não batem com bosses ativos");
        Check(layout.Portals.Count == 4 * layout.Rooms.Count, $"seed {seed}: esperados 4 portais por sala");
        var again = MazeGenerator.Generate(config, (ulong)seed, active.Reverse());
        Check(layout.Fingerprint() == again.Fingerprint(), $"seed {seed}: não é determinístico");
        fingerprints.Add(layout.Fingerprint());
        loops += report.Loops;
        deadEnds += report.DeadEnds;
    }
    catch (Exception e)
    {
        failures.Add($"seed {seed}: {e.Message}");
    }
}
watch.Stop();
Check(fingerprints.Count == seeds, $"só {fingerprints.Count} topologias distintas em {seeds} seeds");

// O validador precisa reprovar mapas quebrados de propósito.
MazeLayout Fresh() => MazeGenerator.Generate(config, 1234, bosses);
void MustFail(string name, Action<MazeLayout> sabotage)
{
    var layout = Fresh();
    sabotage(layout);
    Check(!MazeValidator.Validate(layout).IsValid, $"validador aceitou mapa quebrado: {name}");
}
void Wall(MazeLayout layout, int x, int y, int side)
{
    var (dx, dy) = Dir.Step(side);
    layout.Openings[layout.Index(x, y)] &= (byte)~side;
    layout.Openings[layout.Index(x + dx, y + dy)] &= (byte)~Dir.Opposite(side);
}
MustFail("região isolada", l => { foreach (int side in Dir.All) if ((l.MaskAt(0, 0) & side) != 0) Wall(l, 0, 0, side); });
MustFail("portais da gruta fechados", l => { foreach (var p in l.Portals.Where(p => p.RoomIndex == 0)) Wall(l, p.X, p.Y, p.Side); });
MustFail("arena com um só acesso", l => { foreach (var p in l.Portals.Where(p => p.RoomIndex == 1).Skip(1)) Wall(l, p.X, p.Y, p.Side); });
MustFail("passagem de um lado só", l => l.Openings[l.Index(5, 0)] ^= (byte)Dir.E);
MustFail("salas sobrepostas", l => l.Rooms.Add(l.Rooms[1] with { BossId = 9 }));

// Regras de combate.
Check(CombatRules.Resolve(20, -1, true, false, 100).Outcome == HitOutcome.Hit, "combate: sem bloqueio deve ferir");
Check(CombatRules.Resolve(20, 0.1f, true, false, 100) is { Outcome: HitOutcome.Parried, Damage: 0 }, "combate: aparar não causa dano");
Check(CombatRules.Resolve(20, 1f, true, false, 100) is { Outcome: HitOutcome.Blocked, Damage: < 5 }, "combate: bloqueio reduz o dano");
Check(CombatRules.Resolve(20, 1f, false, false, 100).Outcome == HitOutcome.Hit, "combate: não se bloqueia pelas costas");
Check(CombatRules.Resolve(20, 1f, true, false, 5).Outcome == HitOutcome.GuardBroken, "combate: sem fôlego a guarda quebra");
Check(CombatRules.Resolve(20, -1, true, true, 100) is { Outcome: HitOutcome.Dodged, Damage: 0 }, "combate: esquiva não causa dano");

Check(CombatRules.Resolve(20, 0.1f, true, false, 100, true).Outcome == HitOutcome.Hit, "combate: golpe imbloqueável");

// Progressão: 4 bosses em qualquer ordem, espada, e os 3 finais.
var state = new Labirinto.GameState();
foreach (int id in new[] { 2, 0, 3 }) Check(state.Defeat(id), $"progressão: boss {id} deveria contar");
Check(!state.SwordPending && !state.Defeat(0) && !state.Defeat(5), "progressão: derrota repetida ou final fora de hora");
Check(state.Defeat(1) && state.SwordPending && !state.HasSword && !state.Victory, "progressão: o 4º boss libera a espada");
Check(!state.ActiveBosses.Any(), "progressão: sem arenas até pegar a espada");
state.TakeSword();
Check(state.HasSword && state.ActiveBosses.SequenceEqual(new[] { 4, 5, 6 }), "progressão: três finais com a espada");
Check(state.Defeat(6) && !state.Victory && state.ActiveBosses.SequenceEqual(new[] { 4, 5 }), "progressão: um final não basta");
Check(!state.Defeat(6) && state.Defeat(4) && !state.Victory, "progressão: dois finais não bastam");
Check(state.Defeat(5) && state.Victory && !state.ActiveBosses.Any(), "progressão: os três finais vencem");

// Orçamento de dificuldade dos bosses.
foreach (var attack in Labirinto.Bosses.AllAttacks.SelectMany(list => list))
{
    Check(attack.Windup >= Labirinto.Bosses.MinWindup, $"balanço: {attack.Name} avisa pouco");
    Check(attack.Damage >= Labirinto.Bosses.MinDamage && attack.Damage <= Labirinto.Bosses.MaxDamage, $"balanço: {attack.Name} fora da faixa de dano");
}
Check(Labirinto.Bosses.All.Length == 7, "devem existir 7 bosses");

// Falas do goblin.
var speech = Labirinto.GoblinLines.Topics.SelectMany(topic => topic.Lines)
    .Concat(Labirinto.GoblinLines.Songs.SelectMany(song => song)).ToList();
Check(speech.Count >= 100, $"goblin: só {speech.Count} falas");
Check(speech.Distinct().Count() == speech.Count, "goblin: há falas repetidas");
Check(speech.All(line => line.Length <= 90), "goblin: fala longa demais para a caixa");
Console.WriteLine($"falas do goblin: {speech.Count}");

var sample = Fresh();
var summary = MazeValidator.Validate(sample);
Console.WriteLine($"{seeds} seeds em {watch.ElapsedMilliseconds} ms (cada uma gerada duas vezes)");
Console.WriteLine($"média por mapa: {loops / seeds} circuitos, {deadEnds / seeds} becos sem saída");
Console.WriteLine($"exemplo (seed 1234): {summary.CorridorCells} células de corredor");
if (failures.Count == 0)
{
    Console.WriteLine("OK: todas as verificações passaram.");
    return 0;
}
Console.WriteLine($"FALHAS ({failures.Count}):");
foreach (var failure in failures.Take(30)) Console.WriteLine("  " + failure);
return 1;
