using UnityEngine;
using ZombieRagdoll.Core;
using ZombieRagdoll.Ragdoll;

namespace ZombieRagdoll.Damage
{
    /// <summary>
    /// Биомеханический приёмник повреждений — единственная точка входа урона
    /// (оружие Этапа 2 зовёт ровно ApplyHit). Локально ослабляет пружины своих
    /// суставов, при сильном импульсе в корпус вызывает шок баланса, передаёт
    /// импульс сегменту и спавнит рану в точке контакта.
    /// </summary>
    public class BioDamageReceiver : MonoBehaviour, IWoundTarget
    {
        [Tooltip("Часть тела для адресации попаданий")]
        [SerializeField] private BodyPart part;

        [Tooltip("Голова, шея, позвоночник — витальные: их уничтожение даёт постоянный ragdoll")]
        [SerializeField] private bool isVital;

        [SerializeField] private float partHealth = 100f;

        [Tooltip("Суставы, которыми управляет часть (для ноги — бедро и колено)")]
        [SerializeField] private ActiveRagdollJoint[] controlledJoints = { };

        [Tooltip("Баланс-контроллер зомби — для нервного шока")]
        [SerializeField] private RagdollBalanceController balance;

        [Tooltip("Порог импульса (Н·с), вызывающий шок при попадании в корпус")]
        [SerializeField] private float shockImpulseThreshold = 35f;

        private float partHealthMax = 100f;
        private Rigidbody body;
        private ZombieRig rig;

        public BodyPart Part => part;
        public bool IsVital => isVital;
        public float Health => partHealth;
        public float HealthMax => partHealthMax;
        public bool IsDestroyed => partHealth <= 0f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            partHealthMax = partHealth > 0f ? partHealth : 1f;
        }

        /// <summary>Реестр ZombieRig привязывает себя к каждой части при старте.</summary>
        public void BindRig(ZombieRig owner)
        {
            rig = owner;
        }

        public void ApplyHit(in HitData hit)
        {
            if (!IsDestroyed)
            {
                // 1. Здоровье части падает.
                partHealth = Mathf.Max(0f, partHealth - hit.Damage);

                // 2. Сила мышцы части = доля здоровья → пружина её суставов слабеет
                // пропорционально: хромота и повисшие руки — следствие, не скрипт.
                float muscle = Mathf.Clamp01(partHealth / partHealthMax);
                foreach (ActiveRagdollJoint joint in controlledJoints)
                {
                    if (joint != null) joint.SetMuscleStrength(muscle);
                }

                // 3. Сильный импульс в корпус — нервный шок: гироскоп глохнет, зомби заваливается.
                if (balance != null && hit.Force >= shockImpulseThreshold && IsTorsoPart(part))
                {
                    balance.ApplyShock(ShockDuration(hit.Force));
                }

                // 4. Витальная часть умерла — постоянный ragdoll всех суставов через реестр.
                if (isVital && IsDestroyed && rig != null)
                {
                    rig.NotifyVitalPartDestroyed(this);
                }
            }

            // 5. Импульс передаётся сегменту даже после смерти части — мёртвая кукла толкается.
            if (body != null)
            {
                body.AddForceAtPosition(hit.Direction * hit.Force, hit.Point, ForceMode.Impulse);
            }

            // 6. Визуальная рана в точной точке контакта.
            WoundSpawner.Spawn(hit.Point, hit.Direction, hit.Type);
        }

        /// <summary>Усиление демпферов суставов части (нервный шок — вялое заваливание).</summary>
        public void ApplyDamperBoost(float factor)
        {
            foreach (ActiveRagdollJoint joint in controlledJoints)
            {
                if (joint != null) joint.ApplyDamperBoost(factor);
            }
        }

        /// <summary>Возврат демпферов суставов части к норме текущей силы мышц.</summary>
        public void RestoreDamping()
        {
            foreach (ActiveRagdollJoint joint in controlledJoints)
            {
                if (joint != null) joint.Restore();
            }
        }

        // Корпус: голова, торс (позвоночник/грудная клетка) и живот (тазовый сегмент).
        private static bool IsTorsoPart(BodyPart candidate)
        {
            return candidate == BodyPart.Head || candidate == BodyPart.Spine || candidate == BodyPart.Abdomen;
        }

        // Длительность шока пропорциональна импульсу: 35 Н·с ≈ 1.15 с, ~170 Н·с — потолок 2.5 с.
        private static float ShockDuration(float force)
        {
            return Mathf.Clamp(0.8f + force * 0.01f, 0.8f, 2.5f);
        }
    }
}
