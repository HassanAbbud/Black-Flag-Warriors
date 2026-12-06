
using UnityEngine;

public class CombatFeedback : MonoBehaviour
{
    [Header("Combat Sounds")]
    [SerializeField] private AudioClip swordHitSound;
    [SerializeField] private AudioClip damagedSound;
    [SerializeField] private AudioClip blockedSound;

    public void OnHit()
    {
        AudioMgr.Instance?.PlaySFX(swordHitSound, transform.position);

        // Keep your existing hit feedback code here.
    }

    public void OnDamaged()
    {
        AudioMgr.Instance?.PlaySFX(damagedSound, transform.position);

        // Keep your existing damage feedback code here.
    }

    public void OnBlocked()
    {
        AudioMgr.Instance?.PlaySFX(blockedSound, transform.position);

        // Keep your existing block feedback code here.
    }
}