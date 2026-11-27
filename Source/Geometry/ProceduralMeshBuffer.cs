using System;
using System.Collections.Generic;
using UnityEngine;

namespace ROProceduralEngine.Geometry
{
    /// <summary>
    /// Sıfır GC sızıntılı (pre-allocated List kapasiteli) 3D prosedürel geometri biriktirici.
    /// Devir yüzeyleri (Lathe), 3D eğrisel borular (Parallel-Transport Swept Tube),
    /// silindirik/konik dikmeler (Frustum) ve halka manifoldlar (Torus) üretir.
    /// </summary>
    public sealed class ProceduralMeshBuffer
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(2048);
        private readonly List<Vector3> _normals = new List<Vector3>(2048);
        private readonly List<Vector2> _uvs = new List<Vector2>(2048);
        private readonly List<Vector4> _tangents = new List<Vector4>(2048);
        private readonly List<int> _triangles = new List<int>(6144);

        public int VertexCount => _vertices.Count;

        public void Clear()
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _tangents.Clear();
            _triangles.Clear();
        }

        public void ApplyToMesh(Mesh targetMesh)
        {
            if (targetMesh == null)
                return;

            targetMesh.Clear();
            if (_vertices.Count == 0)
                return;

            targetMesh.SetVertices(_vertices);
            targetMesh.SetNormals(_normals);
            targetMesh.SetUVs(0, _uvs);
            targetMesh.SetTangents(_tangents);
            targetMesh.SetTriangles(_triangles, 0, true);
            targetMesh.RecalculateBounds();
        }

        /// <summary>
        /// Yerel Y ekseni etrafında (origin ve eksen yönelimli) katı veya kapalı devir yüzeyi ekler.
        /// Profile: Vector2(radius, localY) - yukarıdan aşağıya sıralı olması dışa bakan normal üretir.
        /// </summary>
        public void AddLathe(
            IList<Vector2> profile,
            int radialSegments,
            Vector3 origin,
            Quaternion rotation,
            bool closeLoop = false,
            float uTile = 1f,
            float vTile = 1f)
        {
            int rows = profile.Count;
            if (rows < 2 || radialSegments < 3)
                return;

            int baseVert = _vertices.Count;
            int cols = radialSegments + 1;

            // Eksenel yay uzunluğu ve 2D profil normalleri
            var vArc = new float[rows];
            var profileNormals2D = new Vector2[rows];
            float totalArc = 0f;

            for (int r = 1; r < rows; r++)
            {
                totalArc += Vector2.Distance(profile[r - 1], profile[r]);
                vArc[r] = totalArc;
            }
            if (totalArc < 1e-5f) totalArc = 1f;

            for (int r = 0; r < rows; r++)
            {
                Vector2 prev = r > 0 ? profile[r - 1] : (closeLoop ? profile[rows - 1] : profile[0]);
                Vector2 next = r < rows - 1 ? profile[r + 1] : (closeLoop ? profile[0] : profile[rows - 1]);
                Vector2 tangent2D = next - prev;
                if (tangent2D.sqrMagnitude < 1e-10f)
                    tangent2D = new Vector2(0f, -1f);
                else
                    tangent2D.Normalize();

                // Yukarıdan aşağıya (dy < 0, dr = 0) inen dış profil için dışa bakan 2D normal = (-dy, dr) = (+1, 0)
                profileNormals2D[r] = new Vector2(-tangent2D.y, tangent2D.x);
            }

            for (int r = 0; r < rows; r++)
            {
                float radius = profile[r].x;
                float y = profile[r].y;
                float v = (vArc[r] / totalArc) * vTile;
                Vector2 n2 = profileNormals2D[r];

                for (int c = 0; c <= radialSegments; c++)
                {
                    float frac = (float)c / radialSegments;
                    float angle = frac * Mathf.PI * 2f;
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);

                    Vector3 localPos = new Vector3(radius * cos, y, radius * sin);
                    Vector3 localNrm = new Vector3(n2.x * cos, n2.y, n2.x * sin).normalized;
                    Vector3 localTan = new Vector3(-sin, 0f, cos);

                    Vector3 wPos = origin + rotation * localPos;
                    Vector3 wNrm = rotation * localNrm;
                    Vector3 wTan = rotation * localTan;

                    _vertices.Add(wPos);
                    _normals.Add(wNrm);
                    _uvs.Add(new Vector2(frac * uTile, v));
                    _tangents.Add(new Vector4(wTan.x, wTan.y, wTan.z, 1f));
                }
            }

            int quadRows = closeLoop ? rows : (rows - 1);
            for (int r = 0; r < quadRows; r++)
            {
                int nextR = (r + 1) % rows;
                for (int c = 0; c < radialSegments; c++)
                {
                    int i0 = baseVert + r * cols + c;
                    int i1 = baseVert + r * cols + c + 1;
                    int i2 = baseVert + nextR * cols + c;
                    int i3 = baseVert + nextR * cols + c + 1;

                    _triangles.Add(i0);
                    _triangles.Add(i1);
                    _triangles.Add(i2);

                    _triangles.Add(i1);
                    _triangles.Add(i3);
                    _triangles.Add(i2);
                }
            }
        }

        /// <summary>
        /// Dış profili et kalınlığıyla iç yüzeye döndürerek çift cidarlı (su geçirmez) çan/oda üretir.
        /// </summary>
        public void AddThickLathe(
            IList<Vector2> outerProfile,
            float thickness,
            int radialSegments,
            float uTile = 1f,
            float vTile = 1f)
        {
            int count = outerProfile.Count;
            if (count < 2) return;

            var combined = new List<Vector2>(count * 2);
            for (int i = 0; i < count; i++)
                combined.Add(outerProfile[i]);

            for (int i = count - 1; i >= 0; i--)
            {
                Vector2 p = outerProfile[i];
                combined.Add(new Vector2(Mathf.Max(0.003f, p.x - thickness), p.y));
            }

            AddLathe(combined, radialSegments, Vector3.zero, Quaternion.identity, closeLoop: true, uTile: uTile, vTile: vTile);
        }

        /// <summary>
        /// İki 3D nokta arasında kapaklı veya açık silindir / kesik koni (dikme, piston, valf gövdesi) ekler.
        /// </summary>
        public void AddCylinderBetween(
            Vector3 p0,
            Vector3 p1,
            float r0,
            float r1,
            int radialSegments = 14,
            bool capStart = true,
            bool capEnd = true)
        {
            Vector3 axis = p1 - p0;
            float len = axis.magnitude;
            if (len < 1e-5f)
                return;

            var path = new Vector3[] { p0, p1 };
            var radii = new float[] { r0, r1 };
            AddSweptTube(path, radii, radialSegments, capStart, capEnd);
        }

        /// <summary>
        /// 4 kontrol noktalı 3D Kübik Bézier eğrisi boyunca bükülmüş boru / manifold (Gooseneck duct, egzoz borusu) üretir.
        /// </summary>
        public void AddBezierTube(
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            float radiusStart,
            float radiusEnd,
            int pathSteps = 14,
            int radialSegments = 14,
            bool capStart = true,
            bool capEnd = true)
        {
            int count = Mathf.Max(3, pathSteps + 1);
            var pts = new Vector3[count];
            var radii = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float omt = 1f - t;
                pts[i] = (omt * omt * omt) * p0
                       + (3f * omt * omt * t) * p1
                       + (3f * omt * t * t) * p2
                       + (t * t * t) * p3;
                radii[i] = Mathf.Lerp(radiusStart, radiusEnd, t);
            }

            AddSweptTube(pts, radii, radialSegments, capStart, capEnd);
        }

        /// <summary>
        /// Parallel-Transport (burulmasız / rotation-minimizing) çerçeve ile 3D boru süpürme (sweep) üreticisi.
        /// </summary>
        public void AddSweptTube(
            IList<Vector3> path,
            IList<float> radii,
            int radialSegments = 14,
            bool capStart = true,
            bool capEnd = true)
        {
            int steps = path.Count;
            if (steps < 2 || radialSegments < 3)
                return;

            var tangents = new Vector3[steps];
            for (int i = 0; i < steps; i++)
            {
                Vector3 dir;
                if (i == 0) dir = path[1] - path[0];
                else if (i == steps - 1) dir = path[steps - 1] - path[steps - 2];
                else dir = path[i + 1] - path[i - 1];

                tangents[i] = dir.sqrMagnitude > 1e-10f ? dir.normalized : Vector3.down;
            }

            // Başlangıç normal vektörü
            Vector3 t0 = tangents[0];
            Vector3 refUp = Mathf.Abs(Vector3.Dot(t0, Vector3.up)) < 0.92f ? Vector3.up : Vector3.right;
            Vector3 nCurr = Vector3.Cross(refUp, t0).normalized;

            int baseVert = _vertices.Count;
            int cols = radialSegments + 1;
            float arcLen = 0f;

            Vector3 firstN = nCurr;
            Vector3 firstB = Vector3.Cross(t0, firstN).normalized;
            Vector3 lastN = firstN;
            Vector3 lastB = firstB;

            for (int s = 0; s < steps; s++)
            {
                if (s > 0)
                {
                    arcLen += Vector3.Distance(path[s - 1], path[s]);
                    // Parallel transport: önceki normali yeni teğet düzlemine izdüşür
                    Vector3 tPrev = tangents[s - 1];
                    Vector3 tNext = tangents[s];
                    Vector3 rotAxis = Vector3.Cross(tPrev, tNext);
                    if (rotAxis.sqrMagnitude > 1e-8f)
                    {
                        float angle = Mathf.Asin(Mathf.Clamp(rotAxis.magnitude, -1f, 1f)) * Mathf.Rad2Deg;
                        if (Vector3.Dot(tPrev, tNext) < 0f)
                            angle = 180f - angle;
                        nCurr = (Quaternion.AngleAxis(angle, rotAxis.normalized) * nCurr).normalized;
                    }
                    // Diklik düzeltmesi
                    nCurr = (nCurr - Vector3.Dot(nCurr, tNext) * tNext).normalized;
                }

                Vector3 tVec = tangents[s];
                // B = T x N => Cross(B, T) = +N (dışa bakan radyal normal garantisi!)
                Vector3 bCurr = Vector3.Cross(tVec, nCurr).normalized;

                if (s == 0) { firstN = nCurr; firstB = bCurr; }
                if (s == steps - 1) { lastN = nCurr; lastB = bCurr; }

                float r = radii[Mathf.Min(s, radii.Count - 1)];
                float vCoord = arcLen * 2.0f;

                for (int c = 0; c <= radialSegments; c++)
                {
                    float u = (float)c / radialSegments;
                    float theta = u * Mathf.PI * 2f;
                    float cos = Mathf.Cos(theta);
                    float sin = Mathf.Sin(theta);

                    Vector3 radialDir = (cos * nCurr + sin * bCurr).normalized;
                    Vector3 ringTan = (-sin * nCurr + cos * bCurr).normalized;

                    _vertices.Add(path[s] + radialDir * r);
                    _normals.Add(radialDir);
                    _uvs.Add(new Vector2(u, vCoord));
                    _tangents.Add(new Vector4(ringTan.x, ringTan.y, ringTan.z, 1f));
                }
            }

            for (int s = 0; s < steps - 1; s++)
            {
                for (int c = 0; c < radialSegments; c++)
                {
                    int i0 = baseVert + s * cols + c;
                    int i1 = baseVert + s * cols + c + 1;
                    int i2 = baseVert + (s + 1) * cols + c;
                    int i3 = baseVert + (s + 1) * cols + c + 1;

                    _triangles.Add(i0);
                    _triangles.Add(i1);
                    _triangles.Add(i2);

                    _triangles.Add(i1);
                    _triangles.Add(i3);
                    _triangles.Add(i2);
                }
            }

            if (capStart && radii[0] > 1e-4f)
            {
                AddDiscCap(path[0], -tangents[0], firstN, firstB, radii[0], radialSegments, flipWinding: true);
            }

            if (capEnd && radii[radii.Count - 1] > 1e-4f)
            {
                AddDiscCap(path[steps - 1], tangents[steps - 1], lastN, lastB, radii[radii.Count - 1], radialSegments, flipWinding: false);
            }
        }

        /// <summary>
        /// Yatay düzlemde (Y = centerY) 360 derece kapalı veya kısmi yay şeklinde simit (Torus) halka/manifold ekler.
        /// Nozül takviye kuşakları, soğutma manifoldları ve türbin aspiratör halkaları için kullanılır.
        /// </summary>
        public void AddTorusRing(
            Vector3 center,
            float majorRadius,
            float tubeRadius,
            int majorSegments = 32,
            int tubeSegments = 10,
            float arcDegrees = 360f,
            float startAngleDeg = 0f)
        {
            bool fullRing = arcDegrees >= 359.5f;
            int steps = Mathf.Max(4, majorSegments);
            int ptCount = fullRing ? (steps + 1) : (steps + 1);

            var path = new Vector3[ptCount];
            var radii = new float[ptCount];

            for (int i = 0; i < ptCount; i++)
            {
                float frac = (float)i / steps;
                float ang = (startAngleDeg + frac * arcDegrees) * Mathf.Deg2Rad;
                path[i] = center + new Vector3(Mathf.Cos(ang) * majorRadius, 0f, Mathf.Sin(ang) * majorRadius);
                radii[i] = tubeRadius;
            }

            AddSweptTube(path, radii, tubeSegments, capStart: !fullRing, capEnd: !fullRing);
        }

        private void AddDiscCap(
            Vector3 center,
            Vector3 capNormal,
            Vector3 frameN,
            Vector3 frameB,
            float radius,
            int radialSegments,
            bool flipWinding)
        {
            int centerIdx = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(capNormal);
            _uvs.Add(new Vector2(0.5f, 0.5f));
            _tangents.Add(new Vector4(frameN.x, frameN.y, frameN.z, 1f));

            int ringStart = _vertices.Count;
            for (int c = 0; c <= radialSegments; c++)
            {
                float u = (float)c / radialSegments;
                float theta = u * Mathf.PI * 2f;
                float cos = Mathf.Cos(theta);
                float sin = Mathf.Sin(theta);

                Vector3 dir = cos * frameN + sin * frameB;
                _vertices.Add(center + dir * radius);
                _normals.Add(capNormal);
                _uvs.Add(new Vector2(0.5f + 0.5f * cos, 0.5f + 0.5f * sin));
                _tangents.Add(new Vector4(frameN.x, frameN.y, frameN.z, 1f));
            }

            for (int c = 0; c < radialSegments; c++)
            {
                int v1 = ringStart + c;
                int v2 = ringStart + c + 1;
                if (flipWinding)
                {
                    _triangles.Add(centerIdx);
                    _triangles.Add(v2);
                    _triangles.Add(v1);
                }
                else
                {
                    _triangles.Add(centerIdx);
                    _triangles.Add(v1);
                    _triangles.Add(v2);
                }
            }
        }
    }
}
