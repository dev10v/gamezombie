using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieRagdoll.Core
{
    /// <summary>Части тела, на которых может висеть BioDamageReceiver.</summary>
    public enum BodyPart
    {
        Head,
        Neck,
        Spine,   // торсовый сегмент (позвоночник + грудная клетка) — витальный
        Abdomen, // тазовый сегмент — не витальный, но проводит шок
        Pelvis,
        UpperArm,
        LowerArm,
        UpperLeg,
        LowerLeg
    }

    /// <summary>Живучесть манекена в целом: жив или переведён в постоянный ragdoll.</summary>
    public enum ZombieVitality
    {
        Alive,
        Destroyed
    }

    /// <summary>
    /// Тонкий реестр частей и суставов одного зомби.
    /// Только координация: собирает ссылки, транслирует урон витальных частей
    /// в постоянный ragdoll и раздаёт события Died/Fell/Recovered. Никакой физики.
    /// </summary>
    public class ZombieRig : MonoBehaviour
    {
        public event Action Died;
        public event Action Fell;
        public event Action Recovered;

        [Tooltip("Баланс-контроллер манекена; находится автоматически, если не задан")]
        [SerializeField] private Ragdoll.RagdollBalanceController balance;

        [Tooltip("Насколько усиливаются демпферы всех суставов в состоянии шока (вялое заваливание)")]
        [SerializeField] private float shockDampingBoost = 1.4f;

        private readonly List<Damage.BioDamageReceiver> parts = new List<Damage.BioDamageReceiver>();
        private readonly List<Ragdoll.ActiveRagdollJoint> joints = new List<Ragdoll.ActiveRagdollJoint>();

        public ZombieVitality Vitality { get; private set; } = ZombieVitality.Alive;

        public IReadOnlyList<Damage.BioDamageReceiver> Parts => parts;
        public Ragdoll.RagdollBalanceController Balance => balance;

        private void Awake()
        {
            GetComponentsInChildren(true, parts);
            GetComponentsInChildren(true, joints);
            if (balance == null) balance = GetComponentInChildren<Ragdoll.RagdollBalanceController>(true);

            foreach (Damage.BioDamageReceiver part in parts) part.BindRig(this);
            if (balance != null) balance.StateChanged += OnBalanceStateChanged;
        }

        private void OnDestroy()
        {
            if (balance != null) balance.StateChanged -= OnBalanceStateChanged;
        }

        /// <summary>
        /// Витальная часть (голова, шея, позвоночник) умерла: все суставы глохнут
        /// навсегда — манекен остаётся лежать как препятствие, вставания нет.
        /// </summary>
        public void NotifyVitalPartDestroyed(Damage.BioDamageReceiver part)
        {
            if (Vitality == ZombieVitality.Destroyed) return;

            Vitality = ZombieVitality.Destroyed;
            foreach (Ragdoll.ActiveRagdollJoint joint in joints)
            {
                if (joint != null) joint.CollapseToRagdoll();
            }

            if (balance != null) balance.MarkDestroyed();
            Died?.Invoke();
        }

        private void OnBalanceStateChanged()
        {
            if (Vitality == ZombieVitality.Destroyed) return;

            switch (balance.State)
            {
                case Ragdoll.RagdollState.Shock:
                    foreach (Damage.BioDamageReceiver part in parts) part.ApplyDamperBoost(shockDampingBoost);
                    break;
                case Ragdoll.RagdollState.Fallen:
                    foreach (Damage.BioDamageReceiver part in parts) part.RestoreDamping();
                    Fell?.Invoke();
                    break;
                case Ragdoll.RagdollState.GettingUp:
                    foreach (Damage.BioDamageReceiver part in parts) part.RestoreDamping();
                    break;
                case Ragdoll.RagdollState.Standing:
                    foreach (Damage.BioDamageReceiver part in parts) part.RestoreDamping();
                    Recovered?.Invoke();
                    break;
            }
        }
    }
}
