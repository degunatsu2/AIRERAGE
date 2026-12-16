using Airerage.Core.Simulation;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// トレーニングのダミーの入力を差し替える（A-3 のダミーの行動の再生。docs/23 T10-18）。SimulationRunner.DummyInputs に入れる。
    /// </summary>
    public interface IDummyInputSource
    {
        /// <summary>ダミー dummy（0 から）のこのティックの入力（差し替えないなら false）。state はダミーの今の状態。</summary>
        bool TryGetDummyInput(int dummy, in CharacterState state, out SimInput input);
    }
}
