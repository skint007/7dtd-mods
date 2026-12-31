using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace FirstPersonBody
{
    /// <summary>fpbody: show the body's state. fpbody &lt;setting&gt; &lt;value&gt;: tune it live.</summary>
    public sealed class ConsoleCmdFirstPersonBody : ConsoleCmdAbstract
    {
        public override bool IsExecuteOnClient => true;

        public override string[] getCommands()
        {
            return new[] { "fpbody" };
        }

        public override string getDescription()
        {
            return "Shows or tunes the first-person body: fpbody [Back|LookBend|Follow|CutWeight <value>]";
        }

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            SdtdConsole console = SingletonMonoBehaviour<SdtdConsole>.Instance;
            if (_params.Count == 2)
            {
                FieldInfo field = typeof(BodyTuning).GetField(_params[0], BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
                if (field == null || !float.TryParse(_params[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                {
                    console.Output(getDescription());
                    return;
                }

                field.SetValue(null, value);
                BodyView.Dirty |= field.Name == nameof(BodyTuning.CutWeight);
            }

            foreach (FieldInfo field in typeof(BodyTuning).GetFields(BindingFlags.Static | BindingFlags.NonPublic))
            {
                console.Output($"{field.Name} = {field.GetValue(null)}");
            }

            console.Output(BodyView.Describe());
        }
    }
}
