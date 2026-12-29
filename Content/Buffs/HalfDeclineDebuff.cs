using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WBHMODE.Common.GlobalNPCs;

namespace WBHMODE.Content.Buffs
{
    public class HalfDeclineDebuff : ModBuff
    {
        private const int DeclineInterval = 12;

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.pvpBuff[Type] = false;
            BuffID.Sets.GrantImmunityWith[Type].Add(ModContent.BuffType<HalfDeclineDebuff>());
        }

        public override void Update(NPC npc, ref int buffIndex)
        {
            // 联机时只有服务器计时、结算。共用血条的附属体节不独立扣血。
            if (Main.netMode == NetmodeID.MultiplayerClient || (npc.realLife >= 0 && npc.realLife != npc.whoAmI))
                return;

            ModGlobalNPC state = npc.GetGlobalNPC<ModGlobalNPC>();
            if (npc.buffTime[buffIndex] <= 0)
            {
                state.EndHalfDecline(npc);
                return;
            }

            // 蠕虫的 ai[1] 存放前一体节的索引，计时必须使用当前体节自己的状态。
            if (state.HalfDeclineBaseLifeMax == 0)
                state.HalfDeclineBaseLifeMax = npc.lifeMax;

            if (++state.HalfDeclineTicks < DeclineInterval)
                return;

            state.HalfDeclineTicks = 0;
            int original = state.HalfDeclineBaseLifeMax;
            int minimum = Math.Max(original / 2, 1);
            if (npc.lifeMax > minimum)
            {
                int decrease = Math.Max(original / 1000, 1);
                state.SetHalfDeclineLifeMax(npc, Math.Max(npc.lifeMax - decrease, minimum));
            }
        }
    }
}
