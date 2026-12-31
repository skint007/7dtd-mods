using System;
using System.Linq;
using Xunit;

namespace ContestedGround.Tests
{
    public class NpcRoleTests
    {
        private static readonly NpcRole[] All = (NpcRole[])Enum.GetValues(typeof(NpcRole));

        private static string With(Func<NpcRole, bool> trait) => string.Join(" ", All.Where(trait));

        [Fact]
        public void Every_role_has_its_row()
        {
            Assert.Equal("Fighter Gunner Officer Prisoner Sentry Quartermaster Scientist Cook", string.Join(" ", All.Select(r => r.Title())));
        }

        [Fact]
        public void Traits()
        {
            Assert.Equal("Quartermaster Scientist Cook", With(r => r.IsStaff()));
            Assert.Equal("Melee Ranged Officer Sentry", With(r => r.IsGuard()));
            Assert.Equal("Sentry Quartermaster Scientist Cook", With(r => r.StandsStill()));
            Assert.Equal("Melee Ranged Officer", With(r => r.PicksUpOthers()));
            Assert.Equal("Melee Ranged Officer Sentry Scientist Cook", With(r => r.Bandages()));
        }

        [Fact]
        public void A_role_is_read_back_from_its_class_name()
        {
            foreach (NpcRole role in All)
            {
                Assert.Equal(role, Npcs.RoleFromClassName(Npcs.ClassName(Factions.ById("duke"), role)));
            }
        }
    }
}
