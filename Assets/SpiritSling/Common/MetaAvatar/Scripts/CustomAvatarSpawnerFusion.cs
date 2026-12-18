// Copyright (c) Meta Platforms, Inc. and affiliates.

/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 * All rights reserved.
 *
 * Licensed under the Oculus SDK License Agreement (the "License");
 * you may not use the Oculus SDK except in compliance with the License,
 * which is provided at the time of installation or download, or which
 * otherwise accompanies this software in either electronic or hard copy form.
 *
 * You may obtain a copy of the License at
 *
 * https://developer.oculus.com/licenses/oculussdk/
 *
 * Unless required by applicable law or agreed to in writing, the Oculus SDK
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Collections;
using Fusion;
using Meta.XR.MultiplayerBlocks.Shared;
using Meta.XR.Samples;
using Oculus.Avatar2;
using UnityEngine;

namespace SpiritSling
{
    [MetaCodeSample("SpiritSling")]
    public class CustomAvatarSpawnerFusion : MonoBehaviour
    {
#pragma warning disable CS0414 // If Avatar SDK not installed these fields are not used, disable warning but retain serialization
        [Tooltip("Control when you want to load the avatar.")]
        [SerializeField]
        private bool loadAvatarWhenConnected = true;

        [SerializeField]
        private GameObject avatarBehavior;

        [Tooltip(
            "If you're using Avatar Sample Assets as fallback avatars, and has manually adapted the preset zip file " +
            "for optimizing app size. Change this to the size of available avatars count in the preset zip file.")]

        // developer might want to delete some avatars from the sample asset zip
        // e.g. the game has a maximum player count, they won't need more unique sample avatars
        [SerializeField]
        private int preloadedSampleAvatarSize = 32;

        [Tooltip("Reduce quality automatically to improve performance when many avatars are spawned.")]
        [SerializeField]
        private bool dynamicLOD = true;

        [SerializeField] private Transform trackingSpace;

        private bool _entitlementCompleted;
        private PlatformInfo _platformInfo;
        private NetworkObject _spawnedAvatar;
#pragma warning restore CS0414

        private void Awake()
        {
            _ = StartCoroutine(GetEntitlementInformationWhenPlatformReady());
        }

        private void OnEnable()
        {
            if (loadAvatarWhenConnected && _entitlementCompleted)
            {
                SpawnAvatar();
            }
        }

        private IEnumerator GetEntitlementInformationWhenPlatformReady()
        {
            // Platform SDK 2xx: let AppEntitlementCheck initialize the platform first, so the building block's
            // AsyncInitialize() reuses that initialization instead of racing it with a second concurrent init.
            while (!AppEntitlementCheck.IsReady)
            {
                yield return null;
            }

            PlatformInit.GetEntitlementInformation(OnEntitlementFinished);
        }

        private void OnEntitlementFinished(PlatformInfo info)
        {
            _platformInfo = info;
            Log.Debug(
                $"Entitlement callback:isEntitled: {info.IsEntitled} oculusName: {info.OculusUser?.OculusID} oculusID: {info.OculusUser?.ID}");

            if (info.IsEntitled)
            {
                OvrAvatarEntitlement.SetAccessToken(info.Token);
            }

            _entitlementCompleted = true;

            if (loadAvatarWhenConnected)
            {
                SpawnAvatar();
            }
        }

        public void SpawnAvatar()
        {
            _ = StartCoroutine(SpawnAvatarWhenRoomReady());
        }

        private IEnumerator SpawnAvatarWhenRoomReady()
        {
            while (isActiveAndEnabled)
            {
                var manager = ConnectionManager.Instance;
                var runner = manager != null ? manager.Runner : null;
                if (runner != null && runner.IsRunning && runner.LocalPlayer.IsRealPlayer)
                {
                    SpawnAvatarForPlayer(runner);
                    yield break;
                }

                yield return null;
            }
        }

        public void SpawnAvatarForPlayer(NetworkRunner runner)
        {
            // Spawn on the player's room runner; another runner can exist without a loaded prefab table.
            if (runner == null || !runner.IsRunning ||
                (_spawnedAvatar != null && _spawnedAvatar.IsValid && _spawnedAvatar.Runner == runner))
            {
                return;
            }

            _spawnedAvatar = runner.Spawn(
                avatarBehavior,
                Vector3.zero,
                Quaternion.identity,
                runner.LocalPlayer,
                (_, obj) => // onBeforeSpawned
                {
                    var avatarBehaviourFusion = obj.GetComponent<CustomAvatarBehaviourFusion>();
                    avatarBehaviourFusion.LocalAvatarIndex = (avatarBehaviourFusion.Object.StateAuthority.PlayerId - 1) % preloadedSampleAvatarSize;
                    if (_platformInfo.IsEntitled)
                    {
                        avatarBehaviourFusion.OculusId = _platformInfo.OculusUser?.ID ?? 0;
                    }

                    avatarBehaviourFusion.DynamicLOD = dynamicLOD;
                    avatarBehaviourFusion.TrackingSpace = trackingSpace;
                }
            );
        }
    }
}
