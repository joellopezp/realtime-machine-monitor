using System.Collections.Concurrent;

namespace MachineMonitor.Core;

/// <summary>
/// Simula un PLC para correr la demo sin hardware. Cada máquina varía alrededor de su velocidad nominal
/// y de vez en cuando entra en un incidente: baja de velocidad, parada o pérdida de comunicación.
/// </summary>
public sealed class SimulatedPlcReader : IPlcReader
{
    private readonly ConcurrentDictionary<string, MachineSimulation> _machines = new();
    private readonly int _seed;

    public SimulatedPlcReader(int seed = 42) => _seed = seed;

    public Task<int> ReadRpmAsync(MachineDefinition machine, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(machine);
        cancellationToken.ThrowIfCancellationRequested();

        var simulation = _machines.GetOrAdd(
            machine.Id,
            id => new MachineSimulation(machine.NominalRpm, new Random(HashCode.Combine(_seed, StableHash(id)))));

        lock (simulation)
        {
            return Task.FromResult(simulation.Next());
        }
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 17;
            foreach (var c in value)
            {
                hash = (hash * 31) + c;
            }

            return hash;
        }
    }

    private enum Phase
    {
        Normal,
        Slowdown,
        Stopped,
        CommunicationLost,
    }

    private sealed class MachineSimulation(int nominalRpm, Random random)
    {
        private Phase _phase = Phase.Normal;
        private int _ticksLeft = random.Next(15, 40);
        private double _rpm = nominalRpm;

        public int Next()
        {
            if (--_ticksLeft <= 0)
            {
                StartNextPhase();
            }

            var target = _phase switch
            {
                Phase.Slowdown => nominalRpm * 0.6,
                Phase.Stopped => 0,
                _ => nominalRpm,
            };

            // Se acerca al objetivo de forma gradual, como un motor real, con algo de ruido.
            // Al frenar baja más rápido y, cerca de cero, se detiene del todo.
            _rpm += (target - _rpm) * (target == 0 ? 0.5 : 0.35);
            if (target == 0 && _rpm < nominalRpm * 0.03)
            {
                _rpm = 0;
            }

            var noise = target > 0 ? (random.NextDouble() - 0.5) * nominalRpm * 0.04 : 0;
            var rpm = (int)Math.Round(Math.Max(0, _rpm + noise));

            if (_phase == Phase.CommunicationLost)
            {
                throw new TimeoutException("Simulación: el PLC no respondió.");
            }

            return rpm;
        }

        private void StartNextPhase()
        {
            if (_phase != Phase.Normal)
            {
                _phase = Phase.Normal;
                _ticksLeft = random.Next(20, 60);
                return;
            }

            var roll = random.NextDouble();
            (_phase, _ticksLeft) = roll switch
            {
                < 0.50 => (Phase.Slowdown, random.Next(8, 15)),
                < 0.85 => (Phase.Stopped, random.Next(10, 20)),
                _ => (Phase.CommunicationLost, random.Next(12, 18)),
            };
        }
    }
}
