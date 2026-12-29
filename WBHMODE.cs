using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WBHMODE.Common.Players;

namespace WBHMODE
{
    internal enum ModMessage : byte
    {
        HalfDeclineProjectileHit
    }

    public class WBHMODE : Mod
    {
        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers || !Main.player[whoAmI].active)
                return;

            if (reader.BaseStream.Length - reader.BaseStream.Position >= sizeof(byte) + sizeof(uint) &&
                (ModMessage)reader.ReadByte() == ModMessage.HalfDeclineProjectileHit)
                Main.player[whoAmI].GetModPlayer<ModGlobalPlayer>().ConfirmProjectileHit(reader.ReadUInt32());
        }
    }
}
