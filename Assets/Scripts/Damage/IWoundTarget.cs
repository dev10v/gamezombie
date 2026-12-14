namespace ZombieRagdoll.Damage
{
    /// <summary>Всё, что может принимать попадания и рождать раны.</summary>
    public interface IWoundTarget
    {
        void ApplyHit(in HitData hit);
    }
}
