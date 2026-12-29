#define DEBUG

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WBHMODE.Content.Buffs;

namespace WBHMODE.Common.GlobalNPCs
{
    internal class ModGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        public static readonly int derelictPercent = 10;

        public bool acidEtchingDebuff; // 酸蚀

        internal int HalfDeclineTicks;
        internal int HalfDeclineBaseLifeMax;
        private (int Life, int Max) halfDeclineRatio;
        private bool syncHalfDeclineLife;

        public bool derelictDebuff; // 破败
        public bool derelictDebuffFlag; // 破败结算
        //public bool derelictDebuffTypeMelee;
        //public bool derelictDebuffTypeRanged;
        //public bool derelictDebuffTypeMagic;
        //public bool derelictDebuffTypeSummoning;

        public int[] derelictDebuffPool = new int[4]; // 血池

        public override void ResetEffects(NPC npc) {
            acidEtchingDebuff = false;
            // 减益被提前移除时，ModBuff.Update 不再执行。
            if (Main.netMode != NetmodeID.MultiplayerClient && HalfDeclineBaseLifeMax > 0 && !npc.HasBuff<HalfDeclineDebuff>())
                EndHalfDecline(npc);

            derelictDebuff = false;
            derelictDebuffFlag = false;
            //derelictDebuffTypeMelee = false;
            //derelictDebuffTypeRanged = false;
            //derelictDebuffTypeMagic = false;
            //derelictDebuffTypeSummoning = false;
        }
        public override void OnSpawn(NPC npc, IEntitySource source)
        {
            derelictDebuffPool[0] = 0;
        }
        public override void UpdateLifeRegen(NPC npc, ref int damage)
        {
            if (derelictDebuffFlag)
            {
                int hurt = derelictDebuffPool.Max();
                // 先获取最大值，再找到最大值的索引，最后通过索引映射到对应的枚举
                DamageClass hurtType = new[] { DamageClass.Melee, DamageClass.Ranged, DamageClass.Magic, DamageClass.Summon }[Array.IndexOf(derelictDebuffPool, derelictDebuffPool.Max())];
                //Main.NewText("Hurt: " + hurt);
                //npc.life -= (int)(hurt * (derelictPercent / 100.0));
                npc.SimpleStrikeNPC(
                    (int)(hurt * (derelictPercent / 100.0)),          // 第1个参数：伤害值
                    1,                               // 第2个参数：打击方向（1=右，-1=左）
                    false,                           // 第3个参数：是否暴击（默认false）
                    0f,                              // 第4个参数：击退力
                    hurtType,                        // 第5个参数：伤害种类
                    false                            // 第6个参数：是否禁止玩家交互（默认false）
                );
                derelictDebuffFlag = false;
                derelictDebuffPool = [0, 0, 0, 0]; // Melee Ranged Magic Summoning
                //Main.NewText("END");
            }
            if (acidEtchingDebuff)
            {
                float v = (float)Math.Sqrt(npc.velocity.X * npc.velocity.X + npc.velocity.Y * npc.velocity.Y);
                npc.lifeRegen -= (int)v;
            }
        }

        internal void SetHalfDeclineLifeMax(NPC npc, int newMax)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || npc.lifeMax == newMax || npc.lifeMax <= 0 || npc.life <= 0)
                return;

            // 连续调整上限时沿用同一比例，避免每次取整都额外扣血。受伤或回血后再重新取样。
            if (halfDeclineRatio.Max == 0 || ScaleHalfDeclineLife(npc.lifeMax) != npc.life)
                halfDeclineRatio = (npc.life, npc.lifeMax);

            npc.life = ScaleHalfDeclineLife(newMax);
            npc.lifeMax = newMax;
            if (Main.netMode == NetmodeID.Server)
            {
                // 效果结束后也要发出复原值，不能用当前有无 Buff 作为发送条件。
                syncHalfDeclineLife = true;
                npc.netUpdate = true;
            }
        }

        private int ScaleHalfDeclineLife(int maxLife) =>
            Math.Max(1, (int)((long)halfDeclineRatio.Life * maxLife / halfDeclineRatio.Max));

        public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
        {
            bool send = syncHalfDeclineLife && npc.life > 0;
            bitWriter.WriteBit(send);
            if (!send)
                return;

            // 原版 SyncNPC 不发送自定义上限，满血时还会省略当前生命值。
            binaryWriter.Write7BitEncodedInt(npc.lifeMax);
            binaryWriter.Write7BitEncodedInt(npc.life);
        }

        public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
        {
            if (!bitReader.ReadBit())
                return;

            int maxLife = binaryReader.Read7BitEncodedInt();
            int life = binaryReader.Read7BitEncodedInt();
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                npc.lifeMax = maxLife;
                npc.life = life;
            }
        }

        internal void EndHalfDecline(NPC npc)
        {
            if (HalfDeclineBaseLifeMax > 0)
                SetHalfDeclineLifeMax(npc, HalfDeclineBaseLifeMax);

            HalfDeclineTicks = 0;
            HalfDeclineBaseLifeMax = 0;
            halfDeclineRatio = default;
        }

        internal void RecoverHalfDecline(NPC npc)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || !npc.active || npc.life <= 0 ||
                npc.lifeMax >= HalfDeclineBaseLifeMax || !npc.HasBuff<HalfDeclineDebuff>())
                return;

            int recovery = Math.Min(Math.Max(HalfDeclineBaseLifeMax / 10, 1), HalfDeclineBaseLifeMax - npc.lifeMax);
            SetHalfDeclineLifeMax(npc, npc.lifeMax + recovery);
        }

        public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            if (derelictDebuff)
            {
                if (hit.DamageType == DamageClass.Melee)
                {
                    derelictDebuffPool[0] += damageDone;
                }
                if (hit.DamageType == DamageClass.Ranged)
                {
                    derelictDebuffPool[1] += damageDone;
                }
                if (hit.DamageType == DamageClass.Magic)
                {
                    derelictDebuffPool[2] += damageDone;
                }
                if (hit.DamageType == DamageClass.Summon)
                {
                    derelictDebuffPool[3] += damageDone;
                }
                //Main.NewText("Damage Class: " + hit.DamageType);
                //npc.ai[0] += damageDone;
                base.OnHitByItem(npc, player, item, hit, damageDone);
            }
            //Main.NewText("POOL: " + derelictDebuffPool[0]);
        }
        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            //Main.NewText("Damage Class: " + hit.DamageType);
            if (derelictDebuff)
            {
                //Main.NewText("Damage Class: " + hit.DamageType);
                if (hit.DamageType == DamageClass.Melee)
                {
                    derelictDebuffPool[0] += damageDone;
                }
                if (hit.DamageType == DamageClass.Ranged)
                {
                    derelictDebuffPool[1] += damageDone;
                }
                if (hit.DamageType == DamageClass.Magic)
                {
                    derelictDebuffPool[2] += damageDone;
                }
                if (hit.DamageType == DamageClass.Summon)
                {
                    derelictDebuffPool[3] += damageDone;
                }
                base.OnHitByProjectile(npc, projectile, hit, damageDone);
            }
        }
    }
}
