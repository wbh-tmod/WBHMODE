using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace WBHMODE.Content.Projectiles
{
    // 独立的爆炸判定留在原地，不继承冲刺倍率和无敌帧，也不占用召唤栏。
    public class VirtualSoldierExplosion : ModProjectile
    {
        private const int Radius = 5 * 16;

        public override string Texture => "WBHMODE/Content/Projectiles/VirtualSoldier";

        public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;

        public override void SetDefaults()
        {
            Projectile.width = Projectile.height = Radius * 2;
            Projectile.hide = true;
            Projectile.friendly = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 2;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
            Projectile.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= Radius * Radius;

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
            VirtualSoldier.TryApplyDerelict(target);

        public override void AI()
        {
            if (Main.dedServ || Projectile.localAI[0]++ > 0)
                return;

            SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);
            for (int i = 0; i < 36; i++)
            {
                Vector2 outward = (MathHelper.TwoPi * i / 36f).ToRotationVector2();
                Dust ring = Dust.NewDustPerfect(Projectile.Center + outward * Radius, DustID.GemRuby, outward * 2f, Scale: 1.4f);
                ring.noGravity = true;
                Dust spark = Dust.NewDustPerfect(Projectile.Center, DustID.Torch, outward * Main.rand.NextFloat(3f, 10f), Scale: 1.8f);
                spark.noGravity = true;
            }
        }
    }
}
