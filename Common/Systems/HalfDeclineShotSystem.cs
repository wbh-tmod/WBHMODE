using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WBHMODE.Common.GlobalProjectiles;

namespace WBHMODE.Common.Systems
{
    // 玩家受伤包中的弹幕下标只在受伤客户端有效，服务器用自己的标识核对来源。
    internal sealed class HalfDeclineShotSystem : ModSystem
    {
        private sealed class Shot(Projectile projectile, HalfDeclineProjectile origin)
        {
            internal readonly int Slot = projectile.whoAmI;
            internal readonly int Type = projectile.type;
            internal readonly HalfDeclineProjectile Origin = origin;
            internal uint LastActive = Main.GameUpdateCount;
        }

        private readonly Dictionary<uint, Shot> shots = new();
        private uint nextId;

        internal uint Track(Projectile projectile, HalfDeclineProjectile origin)
        {
            do { nextId++; } while (nextId == 0 || shots.ContainsKey(nextId));
            shots.Add(nextId, new Shot(projectile, origin));
            return nextId;
        }

        internal void ResolveHit(uint id, int projectileType)
        {
            if (shots.TryGetValue(id, out Shot shot) && shot.Type == projectileType)
                shot.Origin.RecoverShooter();
        }

        public override void PostUpdateProjectiles()
        {
            if (Main.netMode != NetmodeID.Server || Main.GameUpdateCount % 60 != 0)
                return;

            // 允许命中通知比弹幕销毁稍晚到达，也清理未经过 OnKill 的弹幕。
            foreach (var (id, shot) in shots)
            {
                Projectile current = Main.projectile[shot.Slot];
                if (current.active && current.TryGetGlobalProjectile(out HalfDeclineProjectile origin) && origin == shot.Origin)
                    shot.LastActive = Main.GameUpdateCount;
                else if (Main.GameUpdateCount - shot.LastActive >= 120)
                    shots.Remove(id);
            }
        }

        public override void ClearWorld() => shots.Clear();
    }
}
