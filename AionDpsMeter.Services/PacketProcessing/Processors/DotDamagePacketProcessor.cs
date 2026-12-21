using AionDpsMeter.Core.Data;
using AionDpsMeter.Core.GameData.Services;
using AionDpsMeter.Core.Models;
using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.PacketProcessing.Routing;
using AionDpsMeter.Services.PacketProcessing.Shared;
using AionDpsMeter.Services.Services.Entity;
using AionDpsMeter.Services.Services.Session;
using Microsoft.Extensions.Logging;

namespace AionDpsMeter.Services.PacketProcessing.Processors
{
    [PacketOpcode(PacketOpcodes.DotDamage)]
    public sealed class DotDamagePacketProcessor : IOpcodeProcessor
    {
        public event EventHandler<PlayerDamage>? DamageReceived;

        private readonly GameDataProvider gameData;
        private readonly EntityTracker entityTracker;
        private readonly CombatSessionManager sessionManager;
        private readonly ILogger<DotDamagePacketProcessor> logger;

        public DotDamagePacketProcessor(EntityTracker entityTracker, CombatSessionManager sessionManager, ILogger<DotDamagePacketProcessor> logger)
        {
            this.entityTracker = entityTracker ?? throw new ArgumentNullException(nameof(entityTracker));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.gameData = GameDataProvider.Instance;
            this.sessionManager = sessionManager;

        }

        public void Process(Packet packet)
        {
            var reader = new PacketReader(packet.Data);

            reader.ReadVarInt(); //len
            reader.ReadU16();    //opcode

            var targetId = reader.ReadVarInt();

            var effectType = reader.ReadU8();
            if ((effectType & 0x02) == 0) return;

            var actorId = reader.ReadVarInt();
            reader.ReadVarInt(); // unknown

            var skillCode = ((int)reader.ReadU32()) / 100;
            if (!DataValidationHelper.IsReasonableSkillCode(skillCode)) return;

            // Before the amount: on yourself it's a heal over time, sent as a negative 10-byte varint
            // that ReadVarInt rejects (it used to log an error per tick).
            if (targetId == actorId) return;

            var damage = reader.ReadVarInt();

            CharacterClass? characterClass;
            if (!gameData.IsTheostone(skillCode))
            {
                characterClass = gameData.GetClassBySkillCode(skillCode);
                if (characterClass == null)
                {
                    logger.LogWarning("Unknown class for skill code: {SkillCode}", skillCode);
                    return;
                }
                if (!gameData.IsDotDamageSkill(skillCode)) return;
                if (gameData.IsHealingSkill(skillCode)) return;
            }
            else
            {
                var player = entityTracker.GetPlayerEntity((int)actorId);
                if (player == null)
                {
                    logger.LogWarning("Unknown player for theostone code: {SkillCode}", skillCode);
                    return;
                }
                characterClass = player.CharacterClass;
            }

            var dmg =  new PlayerDamage
            {
                DateTime = DateTime.Now,
                SourceEntity = entityTracker.GetOrCreateSessionPlayer((int)actorId, characterClass),
                TargetEntity = entityTracker.GetOrCreateTargetEntity((int)targetId),
                Skill = gameData.GetSkillOrDefault(skillCode),
                CharacterClass = characterClass,
                Damage = damage,
                IsDot = true,
            };

            sessionManager.ProcessDamageEvent(dmg);
        }

      
    }
}
