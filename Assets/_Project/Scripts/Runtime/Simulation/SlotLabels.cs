using System.Globalization;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// 名前のない人の呼び方「P1」「CPU2」の文字列。頭上の札や右上の札が毎フレーム読むので、作り直さずに使い回す。
    /// </summary>
    public static class SlotLabels
    {
        private static readonly string[] Players = Make("P");
        private static readonly string[] Cpus = Make("CPU");

        /// <summary>index 番（0 から）の人の呼び方。</summary>
        public static string Player(int index) => Get(Players, "P", index);

        /// <summary>index 番（0 から）の CPU の呼び方。</summary>
        public static string Cpu(int index) => Get(Cpus, "CPU", index);

        private static string Get(string[] labels, string head, int index)
        {
            return index >= 0 && index < labels.Length ? labels[index] : Compose(head, index);
        }

        private static string[] Make(string head)
        {
            // 試合に出られるのは 8 人まで。観戦の人の分も含めて余裕を持たせる。
            var labels = new string[16];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = Compose(head, i);
            }
            return labels;
        }

        private static string Compose(string head, int index) => head + (index + 1).ToString(CultureInfo.InvariantCulture);
    }
}
