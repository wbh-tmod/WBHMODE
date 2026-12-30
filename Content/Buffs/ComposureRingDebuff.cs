using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Terraria.ID;
using Terraria;
using Terraria.ModLoader;
using WBHMODE.Common.Players;

namespace WBHMODE.Content.Buffs
{
    public class ComposureRingDebuff : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.pvpBuff[Type] = false;
            //Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = false;
            BuffID.Sets.GrantImmunityWith[Type].Add(ModContent.BuffType<ComposureRingDebuff>());
        }
        public override void Update(Player player, ref int buffIndex)
        {
            // 最后一次更新时剩余时间已经归零，避免额外阻挡一帧。
            player.GetModPlayer<ModGlobalPlayer>().composureRingDebuff = player.buffTime[buffIndex] > 0;
        }
    }
}
