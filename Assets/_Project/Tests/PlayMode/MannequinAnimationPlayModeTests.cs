using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 2 animation content: the generic Animator plays the 9 extracted
    /// clips on the mannequin skeleton, the default state is Idle_A and the root bone never turns.
    /// </summary>
    public sealed class MannequinAnimationPlayModeTests
    {
        private const string MannequinBluePath = "Assets/_Project/Prefabs/Props/Mannequin_Blue.prefab";

        [UnityTest]
        public IEnumerator Mannequin_PlaysAllNineClips_WithoutRootRotation()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(MannequinBluePath);
            Assert.IsNotNull(prefab);
            GameObject instance = Object.Instantiate(prefab);
            yield return null;
            yield return null;

            Animator animator = instance.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "Mannequin Model must have an Animator.");
            Assert.IsFalse(animator.applyRootMotion, "Animator.applyRootMotion must stay off.");
            Assert.AreEqual("CharacterAnimator", animator.runtimeAnimatorController.name);

            // Default state: Idle_A.
            yield return new WaitForSeconds(0.2f);
            AnimatorStateInfo initial = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(initial.IsName("Idle_A"), "Default state must be Idle_A.");
            Assert.Greater(initial.normalizedTime, 0f, "Idle_A must be advancing.");

            Transform rootBone = null;
            var animatedBones = new List<Transform>();
            foreach (Transform t in instance.GetComponentsInChildren<Transform>())
            {
                if (t.name == "root")
                {
                    rootBone = t;
                }

                if (t.name == "hips" || t.name == "chest" || t.name == "upperarm.r" || t.name == "head")
                {
                    animatedBones.Add(t);
                }
            }

            Assert.IsNotNull(rootBone, "root bone missing");
            Assert.IsTrue(animatedBones.Count >= 3, "Expected skeleton bones not found");
            Quaternion rootRest = rootBone.localRotation;

            // Idle_A actually moves the skeleton.
            Dictionary<Transform, Quaternion> before = animatedBones.ToDictionary(t => t, t => t.localRotation);
            yield return new WaitForSeconds(0.5f);
            float maxIdleDelta = animatedBones.Max(t => Quaternion.Angle(before[t], t.localRotation));
            Assert.Greater(maxIdleDelta, 0.2f, "Idle_A must animate the skeleton (no visible bone movement).");

            string[] clips =
            {
                "Idle_A", "Walking_A", "Running_A", "Jump_Start", "Jump_Idle", "Jump_Land",
                "Walking_Backwards", "Running_Strafe_Left", "Running_Strafe_Right",
            };
            foreach (string clipName in clips)
            {
                animator.Play(clipName, 0, 0f);
                yield return null;
                animator.Update(0.2f);
                yield return null;

                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                Assert.IsTrue(info.IsName(clipName), $"State '{clipName}' did not start (got hash {info.shortNameHash}).");
                Assert.Greater(info.length, 0.5f, clipName + " has no length.");
                Assert.Less(Quaternion.Angle(rootRest, rootBone.localRotation), 1.5f,
                    clipName + " rotates the root bone; strafe clips must not steer the character.");

                // The clip must drive at least one non-root bone over the next 0.2 s.
                Dictionary<Transform, Quaternion> snapshot = animatedBones.ToDictionary(t => t, t => t.localRotation);
                animator.Update(0.2f);
                yield return null;
                float moved = animatedBones.Max(t => Quaternion.Angle(snapshot[t], t.localRotation));
                Assert.Greater(moved, 0.01f, clipName + " did not animate any bone over 0.2 s.");
            }

            Object.Destroy(instance);
        }
    }
}
