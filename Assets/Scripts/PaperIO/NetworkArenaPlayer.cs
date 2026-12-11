using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PaperIO
{
    public class NetworkArenaPlayer : NetworkBehaviour
    {
        public static readonly List<NetworkArenaPlayer> AllPlayers = new List<NetworkArenaPlayer>();

        public NetworkVariable<Vector2> NetworkPosition = new NetworkVariable<Vector2>(
            Vector2.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<Vector2> NetworkDirection = new NetworkVariable<Vector2>(
            Vector2.up,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<float> TerritoryPercent = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<FixedString32Bytes> PlayerName = new NetworkVariable<FixedString32Bytes>(
            "PLAYER",
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        private SpriteRenderer _body;
        private SpriteRenderer _shadow;
        private float _sendTimer;

        private void Awake()
        {
            var shadowGo = new GameObject("NetworkShadow");
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0.08f, -0.12f, 0f);
            shadowGo.transform.localScale = Vector3.one * 0.96f;
            _shadow = shadowGo.AddComponent<SpriteRenderer>();
            _shadow.sprite = ProceduralSprites.RoundedSquare;
            _shadow.color = Palette.Shadow;
            _shadow.sortingOrder = 6;

            var bodyGo = new GameObject("NetworkBody");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localScale = Vector3.one * 0.86f;
            _body = bodyGo.AddComponent<SpriteRenderer>();
            _body.sprite = ProceduralSprites.RoundedSquare;
            _body.color = Palette.AccentCyan;
            _body.sortingOrder = 9;
        }

        public override void OnNetworkSpawn()
        {
            AllPlayers.Add(this);

            if (IsOwner)
            {
                var gameManager = FindAnyObjectByType<GameManager>();
                if (gameManager != null)
                {
                    PlayerName.Value = gameManager.Player != null && gameManager.Player.DisplayName != null
                        ? new FixedString32Bytes(gameManager.Player.DisplayName)
                        : "PLAYER";
                }

                if (_body != null) _body.enabled = false;
                if (_shadow != null) _shadow.enabled = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            AllPlayers.Remove(this);
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner)
            {
                var gameManager = FindAnyObjectByType<GameManager>();
                if (gameManager != null)
                {
                    var position = gameManager.Player != null ? gameManager.Player.Position : Vector2.zero;
                    NetworkPosition.Value = position;
                    NetworkDirection.Value = gameManager.Player != null
                        ? gameManager.Player.ForwardDir
                        : Vector2.up;
                    TerritoryPercent.Value = gameManager.PlayerPercent;
                }
            }
            else
            {
                transform.position = new Vector3(NetworkPosition.Value.x, NetworkPosition.Value.y, 0f);

                if (NetworkDirection.Value.sqrMagnitude > 0.01f)
                {
                    float angle = Mathf.Atan2(NetworkDirection.Value.y, NetworkDirection.Value.x) * Mathf.Rad2Deg - 90f;
                    transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }
    }
}
