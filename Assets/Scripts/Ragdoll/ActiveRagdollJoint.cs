using UnityEngine;

namespace ZombieRagdoll.Ragdoll
{
    /// <summary>
    /// PD-контроллер одного сустава активного ragdoll.
    /// Удерживает целевую позу через targetRotation + Slerp Drive (сферические суставы)
    /// или Angular XDrive + Angular YZDrive (шарнирные), принимает команды ослабления пружины.
    /// </summary>
    [RequireComponent(typeof(ConfigurableJoint))]
    public class ActiveRagdollJoint : MonoBehaviour
    {
        [Tooltip("Тело родителя (connected body сустава); берётся из сустава, если не задано")]
        [SerializeField] private Rigidbody connectedBody;

        [Tooltip("Slerp Drive для сферических суставов; выкл — шарнирный режим XDrive+YZDrive")]
        [SerializeField] private bool useSlerpDrive = true;

        [Tooltip("Position Spring здоровой мышцы")]
        [SerializeField] private float baseSpring = 1200f;

        [Tooltip("Position Damper здоровой мышцы")]
        [SerializeField] private float baseDamper = 80f;

        [Tooltip("Maximum Force дравов")]
        [SerializeField] private float maxForce = 6000f;

        private ConfigurableJoint joint;
        private float currentSpring;
        private float currentDamper;

        /// <summary>0 — паралич (конечность висит), 1 — здоровая мышца.</summary>
        public float MuscleStrength { get; private set; } = 1f;

        /// <summary>Целевая поза в координатах сустава, снятая со «здравой» стойки при старте.</summary>
        public Quaternion RestJointRotation { get; private set; } = Quaternion.identity;

        private void Awake()
        {
            joint = GetComponent<ConfigurableJoint>();
            if (connectedBody == null) connectedBody = joint.connectedBody;

            // Сегменты одного манекена не сталкиваются между собой — вторая линия
            // защиты после матрицы слоёв ZombieBody x ZombieBody = off.
            joint.enableCollision = false;
            joint.enablePreprocessing = false;

            // Эталонная поза: ориентация тела относительно родительского тела на момент
            // старта — манекен собирается в редакторе уже в «здравой» стойке.
            RestJointRotation = connectedBody != null
                ? Quaternion.Inverse(connectedBody.rotation) * transform.rotation
                : transform.localRotation;
            joint.targetRotation = RestJointRotation;

            currentSpring = baseSpring;
            currentDamper = baseDamper;
            ApplyDrives();
        }

        /// <summary>Задаёт силу мышцы 0..1 и переписывает дравы:
        /// Spring = baseSpring x strength, Damper = baseDamper x sqrt(strength) —
        /// квадратный корень не даёт слабеющей мышце заставлять конечность флаттерать.</summary>
        public void SetMuscleStrength(float value)
        {
            MuscleStrength = Mathf.Clamp01(value);
            currentSpring = baseSpring * MuscleStrength;
            currentDamper = baseDamper * Mathf.Sqrt(MuscleStrength);
            ApplyDrives();
        }

        /// <summary>Цель позы в координатах сустава (targetRotation сустава).</summary>
        public void SetTargetRotation(Quaternion targetLocal)
        {
            joint.targetRotation = targetLocal;
        }

        /// <summary>Возвращает цель позы к эталонной стойке.</summary>
        public void RestoreToRestPose()
        {
            joint.targetRotation = RestJointRotation;
        }

        /// <summary>Spring/Damper → 0: сустав мёртв, конечность висит.</summary>
        public void CollapseToRagdoll()
        {
            currentSpring = 0f;
            currentDamper = 0f;
            ApplyDrives();
        }

        /// <summary>Возврат пружины и демпфера к базовым значениям текущей силы мышцы.</summary>
        public void Restore()
        {
            SetMuscleStrength(MuscleStrength);
        }

        /// <summary>Временное усиление демпфера (нервный шок — вялое заваливание).</summary>
        public void ApplyDamperBoost(float factor)
        {
            currentDamper = baseDamper * Mathf.Sqrt(MuscleStrength) * factor;
            ApplyDrives();
        }

        private void ApplyDrives()
        {
            // JointDrive — структура: пишем только через локальную копию.
            if (useSlerpDrive)
            {
                joint.rotationDriveMode = RotationDriveMode.Slerp;
                JointDrive slerp = joint.slerpDrive;
                slerp.positionSpring = currentSpring;
                slerp.positionDamper = currentDamper;
                slerp.maximumForce = maxForce;
                joint.slerpDrive = slerp;
            }
            else
            {
                JointDrive x = joint.angularXDrive;
                x.positionSpring = currentSpring;
                x.positionDamper = currentDamper;
                x.maximumForce = maxForce;
                joint.angularXDrive = x;

                JointDrive yz = joint.angularYZDrive;
                yz.positionSpring = currentSpring;
                yz.positionDamper = currentDamper;
                yz.maximumForce = maxForce;
                joint.angularYZDrive = yz;
            }
        }
    }
}
