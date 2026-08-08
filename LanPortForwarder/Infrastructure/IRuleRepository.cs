using System.Collections.Generic;
using LanPortForwarder.Models;

namespace LanPortForwarder.Infrastructure
{
    public interface IRuleRepository
    {
        IList<ForwardRule> Load();

        void Save(IEnumerable<ForwardRule> rules);
    }
}
