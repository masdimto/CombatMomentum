using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using TerrariaApi.Server;
using TShockAPI;

namespace CombatMomentumPlugin
{
    [ApiVersion(2, 1)]
    public class CombatMomentum : TerrariaPlugin
    {
        public override string Name => "CombatMomentum";
        public override Version Version => new Version(1, 0, 0);
        public override string Author => "CustomPlugin";
        public override string Description => "Meningkatkan dinamika pertarungan dengan sistem Boss Adrenaline bertahap dan indikator Critical Hit.";

        private int[] noHitTicks = new int[Main.maxPlayers];
        private int[] currentTier = new int[Main.maxPlayers];
        private int[] lastPlayerLife = new int[Main.maxPlayers];
        private int updateCounter = 0;

        public CombatMomentum(Main game) : base(game) { }

        public override void Initialize()
        {
            ServerApi.Hooks.GameUpdate.Register(this, OnGameUpdate);
            ServerApi.Hooks.NpcStrike.Register(this, OnNpcStrike);
            ServerApi.Hooks.ServerLeave.Register(this, OnServerLeave);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ServerApi.Hooks.GameUpdate.Deregister(this, OnGameUpdate);
                ServerApi.Hooks.NpcStrike.Deregister(this, OnNpcStrike);
                ServerApi.Hooks.ServerLeave.Deregister(this, OnServerLeave);
            }
            base.Dispose(disposing);
        }

        private void OnServerLeave(LeaveEventArgs args)
        {
            if (args.Who >= 0 && args.Who < Main.maxPlayers)
            {
                noHitTicks[args.Who] = 0;
                currentTier[args.Who] = 0;
                lastPlayerLife[args.Who] = 0;
            }
        }

        // 1. Visual Indikator saat Critical Hit
        private void OnNpcStrike(NpcStrikeEventArgs args)
        {
            if (args.Handled || !args.Critical || args.Npc == null || !args.Npc.active)
                return;

            float posX = args.Npc.Center.X + Main.rand.Next(-16, 17);
            float posY = args.Npc.Top.Y - 14f;

            NetMessage.SendData(119, -1, -1, NetworkText.FromLiteral("★ CRIT! ★"), (int)Color.Gold.PackedValue, posX, posY);
        }

        private bool IsAnyBossAlive()
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active && (npc.boss || npc.type == NPCID.EaterofWorldsHead))
                {
                    return true;
                }
            }
            return false;
        }

        // 2. Sistem Adrenaline Bertahap saat Melawan Boss
        private void OnGameUpdate(EventArgs args)
        {
            if (!IsAnyBossAlive())
            {
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    noHitTicks[i] = 0;
                    currentTier[i] = 0;
                    if (Main.player[i] != null && Main.player[i].active)
                        lastPlayerLife[i] = Main.player[i].statLife;
                }
                return;
            }

            updateCounter++;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player player = Main.player[i];
                if (player == null || !player.active || player.dead)
                {
                    noHitTicks[i] = 0;
                    currentTier[i] = 0;
                    lastPlayerLife[i] = 0;
                    continue;
                }

                if (lastPlayerLife[i] == 0)
                    lastPlayerLife[i] = player.statLife;

                if (player.statLife < lastPlayerLife[i])
                {
                    if (noHitTicks[i] >= 180 || currentTier[i] > 0)
                    {
                        NetMessage.SendData(119, -1, -1, NetworkText.FromLiteral("💔 ADRENALINE BROKEN!"), (int)Color.Red.PackedValue, player.Center.X, player.Top.Y - 16f);
                    }
                    noHitTicks[i] = 0;
                    currentTier[i] = 0;
                }

                lastPlayerLife[i] = player.statLife;
                noHitTicks[i]++;

                if (noHitTicks[i] >= 1800 && currentTier[i] < 3)
                {
                    currentTier[i] = 3;
                    NetMessage.SendData(119, -1, -1, NetworkText.FromLiteral("🔥 MAX ADRENALINE! 🔥"), (int)Color.OrangeRed.PackedValue, player.Center.X, player.Top.Y - 20f);
                }
                else if (noHitTicks[i] >= 1200 && currentTier[i] < 2)
                {
                    currentTier[i] = 2;
                    NetMessage.SendData(119, -1, -1, NetworkText.FromLiteral("⚡ ADRENALINE TIER 2!"), (int)Color.Gold.PackedValue, player.Center.X, player.Top.Y - 20f);
                }
                else if (noHitTicks[i] >= 600 && currentTier[i] < 1)
                {
                    currentTier[i] = 1;
                    NetMessage.SendData(119, -1, -1, NetworkText.FromLiteral("⚡ ADRENALINE TIER 1!"), (int)Color.Cyan.PackedValue, player.Center.X, player.Top.Y - 20f);
                }

                if (updateCounter % 60 == 0 && currentTier[i] > 0)
                {
                    ApplyTierBuffs(i, currentTier[i]);
                }
            }
        }

        private void ApplyTierBuffs(int playerIdx, int tier)
        {
            int buffDuration = 180;

            if (tier >= 1)
            {
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Swiftness, buffDuration);
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Regeneration, buffDuration);
            }

            if (tier >= 2)
            {
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Ironskin, buffDuration);
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Endurance, buffDuration);
            }

            if (tier >= 3)
            {
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Wrath, buffDuration);
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Rage, buffDuration);
                NetMessage.SendData(55, playerIdx, -1, null, playerIdx, BuffID.Lifeforce, buffDuration);
            }
        }
    }
}
