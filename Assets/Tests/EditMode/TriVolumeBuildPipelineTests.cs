using System.Collections.Generic;
using NUnit.Framework;
using TriVoxel.Experimental.Volume3D;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriVolumeBuildPipelineTests
    {
        [Test]
        public void TryBuildFromContour_FailsForInvalidContour()
        {
            TriVolumeGenerationSettings settings = TriVolumeGenerationSettings.CreateDefault();

            bool built = TriVolumeBuildPipeline.TryBuildFromContour(
                new List<Vector2> { Vector2.zero, Vector2.right },
                null,
                settings,
                out TriVolumeBuildArtifacts artifacts,
                out string error);

            Assert.That(built, Is.False);
            Assert.That(error, Does.Contain("contour"));
            Assert.That(artifacts.Vertices, Is.Empty);
            Assert.That(artifacts.Triangles, Is.Empty);
        }

        [Test]
        public void TryBuildFromContour_BuildsSurfaceForExposedVoxelMode()
        {
            TriVolumeGenerationSettings settings = TriVolumeGenerationSettings.CreateDefault();
            settings.resolutionX = 4;
            settings.resolutionY = 4;
            settings.resolutionZ = 2;
            settings.thickness = 1f;
            settings.centerDepthAroundZero = true;
            settings.useDepthMap = false;
            settings.minDepthFill = 1f;
            settings.generateTwoSidedFaces = false;
            settings.surfaceExtractionMode = TriVolumeSurfaceExtractionMode.ExposedVoxelFaces;
            settings.buildTetraVolume = false;

            bool built = TriVolumeBuildPipeline.TryBuildFromContour(
                new List<Vector2>
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                },
                null,
                settings,
                out TriVolumeBuildArtifacts artifacts,
                out string error);

            Assert.That(built, Is.True);
            Assert.That(string.IsNullOrEmpty(error), Is.True);
            Assert.That(artifacts.Resolution, Is.EqualTo(new Vector3Int(4, 4, 2)));
            Assert.That(artifacts.Occupancy.Length, Is.EqualTo(4 * 4 * 2));
            Assert.That(artifacts.Vertices.Length, Is.GreaterThan(0));
            Assert.That(artifacts.Triangles.Length, Is.GreaterThan(0));
            Assert.That(artifacts.Normals.Length, Is.EqualTo(artifacts.Vertices.Length));
            Assert.That(artifacts.Uv.Length, Is.EqualTo(artifacts.Vertices.Length));
            Assert.That(artifacts.TetraVertices, Is.Empty);
            Assert.That(artifacts.Tetrahedra, Is.Empty);
        }
    }
}
