using System.Collections.Generic;
using UnityEngine;
using ZombieRagdoll.Core;
using ZombieRagdoll.Damage;

namespace ZombieRagdoll.Tests
{
    /// <summary>
    /// Плей-тестовый отправитель попаданий: клавиши шлют HitData с заданными
    /// Force/Damage в ближайший BioDamageReceiver нужной части. Удаляется из
    /// билдов вместе с тестовой сценой; в ядро не входит.
    /// </summary>
    public class DebugHitSender : MonoBehaviour
    {
        [Header("Клавиша 1 — голова (витальная: постоянный ragdoll)")]
        [SerializeField] private float headForce = 60f;
        [SerializeField] private float headDamage = 70f;

        [Header("Клавиша 2 — грудь (шок-падение: Force >= 35 Н·с)")]
        [SerializeField] private float chestForce = 50f;
        [SerializeField] private float chestDamage = 25f;

        [Header("Клавиша 3 — голень (хромота: пружина слабеет пропорционально)")]
        [SerializeField] private float shinForce = 20f;
        [SerializeField] private float shinDamage = 15f;

        [Header("Клавиша 4 — плечо (повисшая рука)")]
        [SerializeField] private float armForce = 15f;
        [SerializeField] private float armDamage = 60f;

        private ZombieRig rig;

        private void Start()
        {
            rig = FindFirstObjectByType<ZombieRig>();
            if (rig == null) Debug.LogWarning("DebugHitSender: ZombieRig не найден в сцене");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SendHit(BodyPart.Head, headForce, headDamage);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SendHit(BodyPart.Spine, chestForce, chestDamage);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SendHit(BodyPart.LowerLeg, shinForce, shinDamage);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SendHit(BodyPart.UpperArm, armForce, armDamage);
        }

        private void SendHit(BodyPart targetPart, float force, float damage)
        {
            if (rig == null) return;

            BioDamageReceiver target = NearestPart(rig.Parts, targetPart);
            if (target == null)
            {
                Debug.LogWarning($"DebugHitSender: в риге нет части {targetPart}");
                return;
            }

            Vector3 point = target.transform.position;
            var hit = new HitData
            {
                Point = point,
                Direction = HitDirection(point),
                Force = force,
                Damage = damage,
                Type = DamageType.Blunt
            };
            target.ApplyHit(hit);
            Debug.Log($"DebugHitSender: {targetPart} ← Force={force} Н·с, Damage={damage}");
        }

        private static BioDamageReceiver NearestPart(IReadOnlyList<BioDamageReceiver> parts, BodyPart part)
        {
            Vector3 origin = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            BioDamageReceiver best = null;
            float bestDistance = float.MaxValue;

            foreach (BioDamageReceiver candidate in parts)
            {
                if (candidate == null || candidate.Part != part) continue;

                float distance = Vector3.SqrMagnitude(candidate.transform.position - origin);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        // Удар от камеры к манекену — имитация выстрела игрока; без камеры — вдоль Z.
        private static Vector3 HitDirection(Vector3 point)
        {
            if (Camera.main != null)
            {
                Vector3 direction = point - Camera.main.transform.position;
                if (direction.sqrMagnitude > 1e-6f) return direction.normalized;
            }

            return Vector3.forward;
        }
    }
}
