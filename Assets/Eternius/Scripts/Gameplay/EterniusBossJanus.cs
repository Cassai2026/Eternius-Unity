using Eternius.Core;
using UnityEngine;

namespace Eternius.Gameplay
{
    // Backwards-compatible wrapper for Level 1 Janus boss callers.
    public class EterniusBossJanus : EterniusBoss
    {
        public static EterniusBossJanus Spawn(EterniusAssetCatalog catalog, Vector3 courtPos, Transform parent = null)
        {
            var data = EterniusGameLoop.Instance?.GetBossData("janus");
            var go = new GameObject("Boss_Janus");
            if (parent != null) go.transform.SetParent(parent, false);

            if (Physics.Raycast(courtPos + Vector3.up * 20f, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore))
                courtPos.y = hit.point.y;
            if (UnityEngine.AI.NavMesh.SamplePosition(courtPos, out var nmHit, 10f, UnityEngine.AI.NavMesh.AllAreas))
                courtPos = nmHit.position;
            go.transform.position = courtPos;

            var own = catalog != null ? catalog.GetPrefab(EterniusBodies.BossModel(catalog, "janus")) : null;
            var prefab = own != null ? own : catalog != null ? catalog.GetPrefab("Models/Characters/ganfaul.glb") : null;
            GameObject body;
            if (prefab != null)
            {
                body = Instantiate(prefab, go.transform);
                body.name = "JanusBody";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                body.transform.localScale = Vector3.one * (own != null ? EterniusBodies.BossScale(EterniusBodies.BossModel(catalog, "janus")) : 1.45f); // the Tripo files are a metre tall
            }
            else
            {
                body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                body.transform.localScale = Vector3.one * 1.45f;
                var c = body.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }

            var boss = go.AddComponent<EterniusBossJanus>();
            boss._ownBody = own != null;
            boss.InitBoss(data, body, true, 1f, 1f);
            return boss;
        }
    }
}
