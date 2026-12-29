using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WBHMODE.Common.Players;
using WBHMODE.Content.Buffs;

namespace WBHMODE.Content.Projectiles
{
    public class VirtualSoldier : ModProjectile
    {
        private const int Tile = 16;
        private const int Second = 60;
        // private const int LockRange = 120 * Tile;
        // private const int DashRange = 30 * Tile;
        // private const int RecallRange = 60 * Tile;
        private const int LockRange = 40 * Tile;
        private const int DashRange = 10 * Tile;
        private const int RecallRange = 20 * Tile;
        private const int AwayDelay = 2 * Second;
        private const int DashCooldown = 2 * Second;
        // private const int FollowThroughDistance = 25 * Tile;
        private const int FollowThroughDistance = 5 * Tile;
        private const int DashSpeed = 32;
        private const float DashDamage = 2f;
        private const int SwingDuration = 12;

        private enum Action
        {
            Fly,
            Swing,
            Dash,
            FollowThrough
        }

        // ai[0] 的初始值为 0，NPC 编号从 0 开始，所以存储编号 + 1。
        private int TargetIndex
        {
            get => (int)Projectile.ai[0] - 1;
            set => Projectile.ai[0] = value + 1;
        }

        private Action State
        {
            get => (Action)Projectile.ai[1];
            set => Projectile.ai[1] = (float)value;
        }

        private ref float StateTicks => ref Projectile.ai[2];
        private bool IsDashing => State is Action.Dash or Action.FollowThrough;

        // 只有所属玩家决定锁敌、发起冲刺和重生，其他客户端按同步的 ai 和速度播放。
        private int awayTicks;
        private int recallTicks;
        private int dashCooldown;
        private Vector2 stepStart;

        public override void SetStaticDefaults()
        {
            Main.projPet[Type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Type] = true;
            ProjectileID.Sets.MinionSacrificable[Type] = true;
            ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        }

        public override void SetDefaults()
        {
            Projectile.width = Projectile.height = 16;
            Projectile.scale = 1.1f;
            Projectile.aiStyle = -1;
            Projectile.timeLeft = 3;
            Projectile.friendly = true;
            Projectile.penetrate = -1;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.netImportant = true;
            Projectile.minionSlots = 1;
            Projectile.minion = true;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 15;
            Projectile.idStaticNPCHitCooldown = 12;
        }

        public override bool MinionContactDamage() => true;

        public override void AI()
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
            {
                Projectile.Kill();
                return;
            }

            if (player.GetModPlayer<ModGlobalPlayer>().VirtualArmyBuff)
                Projectile.timeLeft = 2;

            if (Projectile.owner == Main.myPlayer)
            {
                float distanceSq = Projectile.DistanceSQ(player.Center);
                awayTicks = distanceSq > DashRange * DashRange ? awayTicks + 1 : 0;
                recallTicks = distanceSq > RecallRange * RecallRange ? recallTicks + 1 : 0;
                if (dashCooldown > 0)
                    dashCooldown--;

                if (recallTicks >= AwayDelay)
                {
                    ExplodeAndRecall(player);
                    return;
                }

                if (!IsDashing)
                    UpdateTarget(player);
            }

            stepStart = Projectile.Center;
            NPC target = TargetIndex >= 0 ? Main.npc[TargetIndex] : null;
            if (IsDashing)
                UpdateDash(target);
            else
                Fly(player, target);

            Projectile.usesLocalNPCImmunity = !IsDashing;
            Projectile.usesIDStaticNPCImmunity = IsDashing;
            StateTicks++;
        }

        private void ChangeAction(Action next)
        {
            State = next;
            StateTicks = 0;
            Projectile.netUpdate = true;
        }

        private bool CanLock(NPC npc) =>
            npc.CanBeChasedBy(Projectile) && Projectile.DistanceSQ(npc.Center) <= LockRange * LockRange;

        private int FindTarget(Player player)
        {
            if (player.HasMinionAttackTargetNPC && CanLock(Main.npc[player.MinionAttackTargetNPC]))
                return player.MinionAttackTargetNPC;

            if (TargetIndex >= 0 && CanLock(Main.npc[TargetIndex]))
                return TargetIndex;

            int closest = -1;
            float bestDistanceSq = LockRange * LockRange;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                float distanceSq = Projectile.DistanceSQ(npc.Center);
                if (distanceSq <= bestDistanceSq && npc.CanBeChasedBy(Projectile))
                {
                    closest = npc.whoAmI;
                    bestDistanceSq = distanceSq;
                }
            }
            return closest;
        }

        private void UpdateTarget(Player player)
        {
            int next = FindTarget(player);
            if (next != TargetIndex)
            {
                TargetIndex = next;
                Projectile.netUpdate = true;
            }

            if (next < 0 || dashCooldown > 0)
                return;

            if (awayTicks >= AwayDelay || Projectile.DistanceSQ(Main.npc[next].Center) > DashRange * DashRange)
                ChangeAction(Action.Dash);
        }

        private Vector2 IdlePosition(Player player)
        {
            int slot = Projectile.minionPos;
            float bob = 4f * MathF.Sin(Main.GameUpdateCount * 0.06f + slot);
            return player.Center + new Vector2(-player.direction * (36 + 26 * (slot % 4)), -34 - 24 * (slot / 4) + bob);
        }

        private void Fly(Player player, NPC target)
        {
            if (State == Action.Swing && StateTicks >= SwingDuration)
                State = Action.Fly;

            Vector2 destination = target?.Center ?? IdlePosition(player);
            Vector2 offset = destination - Projectile.Center;
            float speed = target == null ? 14f : 11f;
            Vector2 desired = offset.SafeNormalize(Vector2.Zero) * Math.Min(speed, offset.Length() * 0.3f);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.25f);
            if (offset.LengthSquared() > 4f && State != Action.Swing)
                Projectile.rotation = offset.ToRotation();
        }

        private void UpdateDash(NPC target)
        {
            if (State == Action.FollowThrough)
            {
                // 只计算命中目标后的路程。最后一步截短，避免多走半格。
                float remaining = FollowThroughDistance - StateTicks * DashSpeed;
                if (remaining <= 0)
                {
                    EndDash();
                    return;
                }
                Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * Math.Min(DashSpeed, remaining);
            }
            else
            {
                // 锁定目标失效或一直无法命中时，退出冲刺，避免永久保留双倍伤害。
                if (target == null || !CanLock(target) || StateTicks >= AwayDelay)
                {
                    EndDash();
                    return;
                }
                Vector2 direction = (target.Center - Projectile.Center).SafeNormalize(Projectile.rotation.ToRotationVector2());
                Projectile.velocity = direction * DashSpeed;
            }
            Projectile.rotation = Projectile.velocity.ToRotation();
        }

        private void EndDash()
        {
            dashCooldown = DashCooldown;
            Projectile.velocity = Vector2.Zero;
            ChangeAction(Action.Fly);
        }

        private void ExplodeAndRecall(Player player)
        {
            Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<VirtualSoldierExplosion>(), Projectile.damage, Projectile.knockBack, Projectile.owner);

            // 复用召唤物，保留召唤栏、武器加成和已有的冲刺冷却。
            if (IsDashing)
                dashCooldown = DashCooldown;
            awayTicks = recallTicks = 0;
            TargetIndex = -1;
            ChangeAction(Action.Fly);
            Projectile.Center = IdlePosition(player);
            Projectile.velocity = Vector2.Zero;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.usesIDStaticNPCImmunity = false;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!IsDashing)
                return null;

            // 用本次移动的整条线段扫过敌怪，计入虚像兵自身的宽高。
            targetHitbox.Inflate(projHitbox.Width / 2, projHitbox.Height / 2);
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), stepStart, Projectile.Center);
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (IsDashing)
                modifiers.SourceDamage *= DashDamage;
        }

        internal static void TryApplyDerelict(NPC target)
        {
            if (Main.rand.NextBool(4))
                target.AddBuff(ModContent.BuffType<DerelictDebuff>(), 5 * Second);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            TryApplyDerelict(target);

            if (State == Action.Dash && target.whoAmI == TargetIndex)
                ChangeAction(Action.FollowThrough);
            else if (State == Action.Fly)
            {
                // 短暂回弹，下一次贴近时仍由引擎负责碰撞和无敌帧。
                Projectile.velocity = -Projectile.rotation.ToRotationVector2() * 6f;
                ChangeAction(Action.Swing);
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            var texture = TextureAssets.Projectile[Type].Value;
            Vector2 center = Projectile.Center - Main.screenPosition;
            float rotation = Projectile.rotation + MathHelper.PiOver2;
            Vector2 origin = texture.Size() / 2f;

            if (IsDashing)
            {
                for (int i = 4; i > 0; i--)
                {
                    float fade = 1f - i * 0.18f;
                    Main.EntitySpriteDraw(texture, center - Projectile.velocity * (0.45f * i), null,
                        Color.OrangeRed * fade, rotation, origin, Projectile.scale * fade, SpriteEffects.None);
                }
            }
            else if (State == Action.Swing)
            {
                float progress = StateTicks / SwingDuration;
                rotation += MathF.Sin(progress * MathHelper.TwoPi) * 0.65f;
                DrawSlash(center, progress);
            }

            Main.EntitySpriteDraw(texture, center, null, Color.White, rotation, origin, Projectile.scale, SpriteEffects.None);
            return false;
        }

        // 用渐细的红白弧光表现挥击，贴图的转动不会改变碰撞范围。
        private void DrawSlash(Vector2 center, float progress)
        {
            float arc = Projectile.rotation + MathHelper.Lerp(-1.2f, 2.2f, progress);
            float fade = MathF.Sin(progress * MathHelper.Pi);
            for (int i = 0; i < 12; i++)
            {
                float strength = 1f - i / 12f;
                float angle = arc - i * 0.14f;
                Vector2 point = center + angle.ToRotationVector2() * (15f + 6f * fade);
                Color color = Color.Lerp(Color.Crimson, Color.White, strength * strength);
                Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, point, new Rectangle(0, 0, 1, 1),
                    color * (strength * fade), angle, new Vector2(0.5f), new Vector2(5f * strength, 4f), SpriteEffects.None);
            }
        }
    }
}
