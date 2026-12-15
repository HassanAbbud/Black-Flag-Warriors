using Ahoy.Core;
using Ahoy.Feel;
using UnityEngine;

namespace Ahoy.Player
{
    // Turns combat events into feel: sparks, shake and flash. Only listens (Observer);
    // the systems that raise the events know nothing about it.
    public sealed class CombatFeedback : MonoBehaviour
    {
        [SerializeField] BalanceConfig balance;
        [SerializeField] PlayerAttack attack;
        [SerializeField] PlayerHealth health;
        [SerializeField] CameraShake shake;
        [SerializeField] HitFlash flash;

        [Header("Pools")]
        [SerializeField] VfxPool lightHit;
        [SerializeField] VfxPool heavyHit;
        [SerializeField] VfxPool block;
        [SerializeField] VfxPool slash;   // the blade's arc on every light swing
        [Tooltip("The arc on strong swings and the Smash, in its own colour. Empty = the light arc.")]
        [SerializeField] VfxPool strongSlash;

        [Header("Sounds (Myles's combat SFX)")]
        [SerializeField] AudioClip lightSwingSound;
        [SerializeField] AudioClip strongSwingSound;
        [SerializeField] AudioClip lightHitSound;
        [SerializeField] AudioClip heavyHitSound;
        [SerializeField] AudioClip damagedSound;
        [SerializeField] AudioClip blockedSound;

        [Header("Sound volumes (1 = the clip as it is)")]
        [SerializeField, Range(0f, 1f)] float lightSwingVolume = 1f;
        [SerializeField, Range(0f, 1f)] float strongSwingVolume = 1f;
        [SerializeField, Range(0f, 1f)] float lightHitVolume = 1f;
        [SerializeField, Range(0f, 1f)] float heavyHitVolume = 1f;

        [Tooltip("Where block sparks appear, in Zahim's local space (metres).")]
        [SerializeField] Vector3 shieldOffset = new Vector3(0f, 1.2f, 0.5f);

        void OnEnable()
        {
            attack.Hit += OnHit;
            attack.Swung += OnSwung;
            health.Damaged += OnDamaged;
            health.Blocked += OnBlocked;
        }

        void OnDisable()
        {
            attack.Hit -= OnHit;
            attack.Swung -= OnSwung;
            health.Damaged -= OnDamaged;
            health.Blocked -= OnBlocked;
        }

        void OnHit(HitReport hit)
        {
            Vector3 away = hit.Point - transform.position;
            away.y = 0f;
            Quaternion facing = away.sqrMagnitude > 0f ? Quaternion.LookRotation(away) : transform.rotation;

            VfxPool pool = hit.Attack.hitVfx == HitVfxKind.Heavy ? heavyHit : lightHit;
            pool.Play(hit.Point, facing);

            // One shake and one hit sound per swing beat, not one per scuttler.
            if (!hit.Hitstopped) return;
            shake.AddTrauma(hit.Attack.shakeTrauma);
            bool isHeavy = hit.Attack.hitVfx == HitVfxKind.Heavy;
            Sfx.Play(isHeavy ? heavyHitSound : lightHitSound, hit.Point, 1f, isHeavy ? heavyHitVolume : lightHitVolume);
        }

        // An arc around Zahim at the swing's height, facing the way he swings.
        void OnSwung(AttackDef swing)
        {
            bool strong = swing.hitVfx == HitVfxKind.Heavy;
            (strong && strongSlash != null ? strongSlash : slash).Play(transform.position + Vector3.up * swing.hitboxCenter.y, transform.rotation);
            Sfx.Play(strong ? strongSwingSound : lightSwingSound, transform.position, 1f, strong ? strongSwingVolume : lightSwingVolume);
        }

        void OnDamaged(Vector3 origin)
        {
            flash.Flash();
            shake.AddTrauma(balance.playerHitTrauma);
            Sfx.Play(damagedSound, transform.position);
        }

        void OnBlocked(Vector3 origin)
        {
            block.Play(transform.TransformPoint(shieldOffset), transform.rotation);
            shake.AddTrauma(balance.blockTrauma);
            Sfx.Play(blockedSound, transform.position);
        }
    }
}