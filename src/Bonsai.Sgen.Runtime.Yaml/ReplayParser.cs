using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class ReplayParser : IParser
    {
        readonly IReadOnlyList<ParsingEvent> events;
        int index;

        public ReplayParser(IReadOnlyList<ParsingEvent> events)
        {
            this.events = events;
        }

        public ParsingEvent? Current => index < events.Count ? events[index] : null;

        public bool MoveNext()
        {
            if (index < events.Count)
                index++;
            return index < events.Count;
        }
    }
}
