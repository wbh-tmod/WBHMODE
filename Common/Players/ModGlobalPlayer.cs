using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using System.Text;
using System.Threading.Tasks;
using Terraria;
using Terraria.ModLoader;
using WBHMODE.Content.Buffs;
using WBHMODE.Common.GlobalNPCs;
using WBHMODE.Common.GlobalProjectiles;
using WBHMODE.Common.Systems;
using Terraria.ID;
using Terraria.DataStructures;
using WBHMODE.Content.Projectiles;
using System.Collections.Specialized;
using Terraria.WorldBuilding;

namespace WBHMODE.Common.Players
{
    public class ModGlobalPlayer : ModPlayer
    {
        private const int ComposureRingCooldownTicks = 3 * 60;
        private int composureRingCooldown;
        public bool composureRingBuff;
        public bool composureRingDebuff;
        internal bool ComposureRingOnCooldown => composureRingCooldown > 0 || composureRingDebuff;

        public int silenceShield;
        public bool silenceArmorBuff;
        public bool silenceArmorTimerBuff;
        public int silenceTimer;

        public bool VirtualArmyBuff;
        private int pendingProjectileType;
        private uint pendingHitTick;

        public override void ResetEffects()
        {
            composureRingBuff = false;
            composureRingDebuff = false;
            silenceShield = 0;
            silenceArmorBuff = false;
            silenceArmorTimerBuff = false;
            silenceTimer = 0;
            VirtualArmyBuff = false;
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer)
                return;

            pendingProjectileType = 0;
            PlayerDeathReason source = info.DamageSource;
            if (info.Cancelled || info.PvP || info.Damage <= 0 || source == null)
                return;

            int index = source.SourceProjectileLocalIndex;
            if ((uint)index < Main.maxProjectiles)
            {
                if (Main.netMode == NetmodeID.Server)
                {
                    // 原版受伤消息先到。弹幕下标只在受伤客户端有效，服务器等它回传标识。
                    pendingProjectileType = source.SourceProjectileType;
                    pendingHitTick = Main.GameUpdateCount;
                    return;
                }

                // 部分敌弹的 owner 是 255，tML 不一定会调用 GlobalProjectile.OnHitPlayer。
                Projectile projectile = Main.projectile[index];
                if (projectile.type == source.SourceProjectileType && projectile.hostile && !projectile.trap)
                    projectile.GetGlobalProjectile<HalfDeclineProjectile>().OnDamagePlayer();
            }
            else if (Main.netMode != NetmodeID.MultiplayerClient && (uint)source.SourceNPCIndex < Main.maxNPCs)
            {
                NPC npc = Main.npc[source.SourceNPCIndex];
                if (npc.active)
                    npc.GetGlobalNPC<ModGlobalNPC>().RecoverHalfDecline(npc);
            }
        }

        internal void ConfirmProjectileHit(uint shotId)
        {
            // 每次受伤只接受一次对应通知，防止重复结算。
            int type = pendingProjectileType;
            pendingProjectileType = 0;
            if (type > 0 && Main.GameUpdateCount - pendingHitTick <= 30)
                ModContent.GetInstance<HalfDeclineShotSystem>().ResolveHit(shotId, type);
        }

        public override void PostHurt(Player.HurtInfo info)
        {
            if (Player.whoAmI != Main.myPlayer || !composureRingBuff || ComposureRingOnCooldown ||
                info.Cancelled || info.Damage <= 0)
                return;

            int wave = Projectile.NewProjectile(Player.GetSource_FromThis(), Player.Center, -Vector2.UnitX,
                ModContent.ProjectileType<ComposureRingProjectile>(), 1, 10, Player.whoAmI);
            if ((uint)wave >= Main.maxProjectiles)
                return;

            // 当次受伤立即进入冷却，避免同一帧内的其他伤害再次触发。
            composureRingCooldown = ComposureRingCooldownTicks;
            composureRingBuff = false;
            Player.ClearBuff(ModContent.BuffType<ComposureRingBuff>());
            Player.AddBuff(ModContent.BuffType<ComposureRingDebuff>(), ComposureRingCooldownTicks);
#if DEBUG
            Player.AddBuff(BuffID.Regeneration, 120);
#endif
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (silenceArmorBuff)
            {
                if (!silenceArmorTimerBuff)
                    silenceShield = 10;
                if (silenceShield > 0)
                    modifiers.ModifyHurtInfo += ModifyHurtInfo_Mod;
            }
        }
        private void ModifyHurtInfo_Mod(ref Player.HurtInfo info)
        {
            // Boss Rush's damage floor is implemented as a dirty modifier
            // TODO -- implementing this correctly would require fully reimplementing all of DR and ADR
            if (info.Damage <= silenceShield)
            {
                silenceShield -= info.Damage;
                info.Cancelled = true;
#if DEBUG
                Player.AddBuff(BuffID.Gills, 180);
#endif
            }
            else
            {
                info.Damage -= silenceShield;
                silenceShield = 0;
#if DEBUG
                Player.AddBuff(BuffID.ObsidianSkin, 180);
#endif
            }
        }
        public override void PreUpdate()
        {
            if (composureRingCooldown > 0)
                composureRingCooldown--;

            if (silenceArmorBuff)
            {
                if (silenceShield != 10 && !silenceArmorTimerBuff)
                {
                    Player.AddBuff(ModContent.BuffType<SilenceArmorTimerBuff>(), 600);
                }
            }
        }
    }
}
