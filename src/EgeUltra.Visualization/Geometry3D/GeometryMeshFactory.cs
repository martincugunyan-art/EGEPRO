using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using EgeUltra.Mathematics.Geometry;

namespace EgeUltra.Visualization.Geometry3D;

public static class GeometryMeshFactory
{
    public static ModelVisual3D Create(SolidKind kind, double a, double b, double h)
    {
        a = Valid(a); b = Valid(b, a); h = Valid(h, a);
        var mesh = kind switch
        {
            SolidKind.Cube => Box(a, a, a),
            SolidKind.RectangularPrism => Box(a, b, h),
            SolidKind.Pyramid => Pyramid(a, b, h),
            SolidKind.Cylinder => Cylinder(a, h, 48, false),
            SolidKind.Cone => Cylinder(a, h, 48, true),
            SolidKind.Sphere => Sphere(a, 24, 16),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        CalculateNormals(mesh);
        var color = kind == SolidKind.Sphere ? Color.FromRgb(54, 197, 240) : Color.FromRgb(77, 124, 254);
        var material = new DiffuseMaterial(new SolidColorBrush(color));
        var model = new GeometryModel3D(mesh, material) { BackMaterial = material };
        return new ModelVisual3D { Content = model };
    }

    private static MeshGeometry3D Box(double x, double y, double z)
    {
        x /= 2; y /= 2; z /= 2;
        var positions = new[]
        {
            new Point3D(-x,-y,-z), new Point3D(x,-y,-z), new Point3D(x,y,-z), new Point3D(-x,y,-z),
            new Point3D(-x,-y,z), new Point3D(x,-y,z), new Point3D(x,y,z), new Point3D(-x,y,z)
        };
        var indices = new[] { 0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4, 1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7 };
        return Mesh(positions, indices);
    }

    private static MeshGeometry3D Pyramid(double x, double y, double h)
    {
        x /= 2; y /= 2; h /= 2;
        var positions = new[]
        {
            new Point3D(-x,-y,-h), new Point3D(x,-y,-h), new Point3D(x,y,-h), new Point3D(-x,y,-h), new Point3D(0,0,h)
        };
        return Mesh(positions, new[] { 0,2,1, 0,3,2, 0,1,4, 1,2,4, 2,3,4, 3,0,4 });
    }

    private static MeshGeometry3D Cylinder(double radius, double height, int segments, bool cone)
    {
        var positions = new List<Point3D>();
        var indices = new List<int>();
        var z0 = -height / 2;
        var z1 = height / 2;
        for (var index = 0; index < segments; index++)
        {
            var angle = 2 * Math.PI * index / segments;
            positions.Add(new Point3D(radius * Math.Cos(angle), radius * Math.Sin(angle), z0));
        }
        if (cone)
        {
            positions.Add(new Point3D(0, 0, z1));
            var apex = segments;
            positions.Add(new Point3D(0, 0, z0));
            var bottom = segments + 1;
            for (var index = 0; index < segments; index++)
            {
                var next = (index + 1) % segments;
                indices.AddRange(new[] { index, next, apex, bottom, next, index });
            }
        }
        else
        {
            for (var index = 0; index < segments; index++)
            {
                var angle = 2 * Math.PI * index / segments;
                positions.Add(new Point3D(radius * Math.Cos(angle), radius * Math.Sin(angle), z1));
            }
            positions.Add(new Point3D(0, 0, z0));
            positions.Add(new Point3D(0, 0, z1));
            var bottom = segments * 2;
            var top = bottom + 1;
            for (var index = 0; index < segments; index++)
            {
                var next = (index + 1) % segments;
                var upper = segments + index;
                var upperNext = segments + next;
                indices.AddRange(new[] { index, next, upperNext, index, upperNext, upper, bottom, next, index, top, upper, upperNext });
            }
        }
        return Mesh(positions, indices);
    }

    private static MeshGeometry3D Sphere(double radius, int segments, int rings)
    {
        var positions = new List<Point3D>();
        var indices = new List<int>();
        for (var ring = 0; ring <= rings; ring++)
        {
            var phi = Math.PI * ring / rings;
            for (var segment = 0; segment <= segments; segment++)
            {
                var theta = 2 * Math.PI * segment / segments;
                positions.Add(new Point3D(radius * Math.Sin(phi) * Math.Cos(theta), radius * Math.Sin(phi) * Math.Sin(theta), radius * Math.Cos(phi)));
            }
        }
        for (var ring = 0; ring < rings; ring++)
        for (var segment = 0; segment < segments; segment++)
        {
            var current = ring * (segments + 1) + segment;
            var next = current + segments + 1;
            indices.AddRange(new[] { current, next, current + 1, current + 1, next, next + 1 });
        }
        return Mesh(positions, indices);
    }

    private static MeshGeometry3D Mesh(IEnumerable<Point3D> positions, IEnumerable<int> indices)
    {
        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection(),
            TriangleIndices = new Int32Collection(),
            Normals = new Vector3DCollection()
        };
        foreach (var position in positions) mesh.Positions.Add(position);
        foreach (var index in indices) mesh.TriangleIndices.Add(index);
        return mesh;
    }

    private static void CalculateNormals(MeshGeometry3D mesh)
    {
        var normals = new Vector3D[mesh.Positions.Count];
        for (var index = 0; index < mesh.TriangleIndices.Count; index += 3)
        {
            var a = mesh.Positions[mesh.TriangleIndices[index]];
            var b = mesh.Positions[mesh.TriangleIndices[index + 1]];
            var c = mesh.Positions[mesh.TriangleIndices[index + 2]];
            var normal = Vector3D.CrossProduct(b - a, c - a);
            if (normal.LengthSquared > 1e-12) normal.Normalize();
            normals[mesh.TriangleIndices[index]] += normal;
            normals[mesh.TriangleIndices[index + 1]] += normal;
            normals[mesh.TriangleIndices[index + 2]] += normal;
        }
        for (var index = 0; index < normals.Length; index++)
        {
            var normal = normals[index];
            if (normal.LengthSquared > 1e-12) normal.Normalize();
            mesh.Normals.Add(normal);
        }
    }

    private static double Valid(double value, double fallback = 0) => double.IsFinite(value) && value > 0 ? value : fallback > 0 ? fallback : 1;
}
