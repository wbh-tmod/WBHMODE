using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WBHMODE.Common.GlobalNPCs;
using WBHMODE.Common.Systems;

namespace WBHMODE.Common.GlobalProjectiles
{
    internal sealed class HalfDeclineProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        private NPC shooter;
        private ModGlobalNPC shooterState;
        private uint shotId;

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || source is not EntitySource_Parent parent)
                return;

            // 追踪发射时的实体实例。弹幕在飞行途中怪物可能才受到半衰。
            if (parent.Entity is NPC npc && !npc.friendly)
            {
                shooter = npc;
                shooterState = npc.GetGlobalNPC<ModGlobalNPC>();
            }
            else if (parent.Entity is Projectile previous && previous.TryGetGlobalProjectile(out HalfDeclineProjectile origin))
            {
                shooter = origin.shooter;
                shooterState = origin.shooterState;
            }
        }

        internal void RecoverShooter()
        {
            // NPC 槽位可能已被下一只同种怪物复用。
            if (shooter != null && shooter.active && Main.npc[shooter.whoAmI] == shooter &&
                shooter.GetGlobalNPC<ModGlobalNPC>() == shooterState)
                shooterState.RecoverHalfDecline(shooter);
        }

        public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter)
        {
            bool track = Main.netMode == NetmodeID.Server && shooter != null && projectile.hostile && !projectile.trap;
            bitWriter.WriteBit(track);
            if (!track)
                return;

            if (shotId == 0)
                shotId = ModContent.GetInstance<HalfDeclineShotSystem>().Track(projectile, this);
            binaryWriter.Write(shotId);
        }

        public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader)
        {
            uint id = bitReader.ReadBit() ? binaryReader.ReadUInt32() : 0;
            if (Main.netMode == NetmodeID.MultiplayerClient)
                shotId = id;
        }

        internal void OnDamagePlayer()
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                RecoverShooter();
            else if (Main.netMode == NetmodeID.MultiplayerClient && shotId != 0)
            {
                // 只回传服务器分配的弹幕标识，不发送 NPC 编号或生命值。
                ModPacket packet = Mod.GetPacket();
                packet.Write((byte)ModMessage.HalfDeclineProjectileHit);
                packet.Write(shotId);
                packet.Send();
            }
        }
    }
}
