using System.Collections.Generic;
using Eternius.Data;

namespace Eternius.World
{
    /// <summary>
    /// Makes every gate level twice as long and wide. Only positions and distances grow:
    /// houses, trees and monsters keep their size, so there is more room between them.
    /// </summary>
    public static class EterniusLevelScale
    {
        public const float Factor = 2f;
        /// <summary>The platform levels grow again, floor and scenery together, so a fight has room to be a big one.</summary>
        public const float Wider = 1.6f;
        public static float Across(LevelData d) => d?.tiles != null && d.tiles.Count > 0 ? Factor * Wider : Factor;

        public static void Apply(LevelData d, EterniusElevation shape = null)
        {
            if (d == null) return;
            float across = Across(d);

            void At(float[] p)
            {
                if (p == null || p.Length < 3) return;
                p[0] *= across;
                p[2] *= across;
                if (shape != null) p[1] += shape.Height(p[0] * EterniusCoords.XSign, p[2]);
            }
            void Segments(List<float[][]> list)
            {
                if (list == null) return;
                foreach (var s in list)
                    if (s != null) foreach (var p in s) At(p);
            }
            void Each<T>(List<T> list, System.Action<T> grow) where T : class
            {
                if (list == null) return;
                foreach (var item in list) if (item != null) grow(item);
            }

            if (d.terrain != null) d.terrain.worldSizeMeters *= across;
            At(d.start?.posMeters);
            Each(d.tiles, x => At(x.posMeters));
            d.tileSizeMeters *= across;
            Each(d.portals, x =>
            {
                At(x.posMeters); At(x.toPosMeters);
                float k = across / Factor;
                x.lookUp *= k; x.lookAhead *= k; x.lookWide *= k; x.lookTall *= k;
            });
            At(d.greatGate?.posMeters);
            if (d.bossCourt != null) { At(d.bossCourt.posMeters); d.bossCourt.radiusMeters *= across; }
            Segments(d.roadSegmentsMeters);
            Segments(d.fenceSegmentsMeters);
            Each(d.plazas, x => { At(x.posMeters); x.radiusMeters *= across; });
            Each(d.ponds, x => { At(x.posMeters); x.radiusMeters *= across; });
            Each(d.barriers, x => { At(x.posMeters); At(x.pierAMeters); At(x.pierBMeters); x.widthMeters *= across; });
            Each(d.buildings, x => At(x.posMeters));
            Each(d.wells, x => At(x.posMeters));
            Each(d.props, x => At(x.posMeters));
            Each(d.extraModels, x => { At(x.posMeters); x.targetHeightMeters *= across / Factor; });
            Each(d.trees, x => At(x.posMeters));
            Each(d.clutter, x => At(x.posMeters));
            Each(d.chests, x => At(x.posMeters));
            Each(d.stages, st =>
            {
                Each(st.lights, x => At(x.posMeters));
                Each(st.wells, x => At(x.posMeters));
                Each(st.guardians, x => At(x.posMeters));
                Each(st.packs, x => At(x.posMeters));
                if (st.holdCircle == null) return;
                At(st.holdCircle.posMeters);
                st.holdCircle.radiusMeters *= across;
                if (st.holdCircle.spawnPointsMeters != null)
                    foreach (var p in st.holdCircle.spawnPointsMeters) At(p);
            });
        }
    }
}
