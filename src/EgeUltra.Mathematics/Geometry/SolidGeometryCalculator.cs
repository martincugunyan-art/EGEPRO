namespace EgeUltra.Mathematics.Geometry;

public enum SolidKind { Cube, RectangularPrism, Pyramid, Cylinder, Cone, Sphere }

public sealed record SolidMeasurement(SolidKind Kind, double Volume, double SurfaceArea, string Formula);

public sealed class SolidGeometryCalculator
{
    public SolidMeasurement Measure(SolidKind kind, double a, double b = 0, double h = 0)
    {
        RequirePositive(a, nameof(a));
        return kind switch
        {
            SolidKind.Cube => new SolidMeasurement(kind, Math.Pow(a, 3), 6 * a * a, "V=a³; S=6a²"),
            SolidKind.RectangularPrism => MeasurePrism(a, b, h),
            SolidKind.Pyramid => MeasurePyramid(a, b, h),
            SolidKind.Cylinder => MeasureCylinder(a, h),
            SolidKind.Cone => MeasureCone(a, h),
            SolidKind.Sphere => new SolidMeasurement(kind, 4 * Math.PI * Math.Pow(a, 3) / 3, 4 * Math.PI * a * a, "V=4πR³/3; S=4πR²"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    public double RectangleSectionArea(double width, double height)
    {
        RequirePositive(width, nameof(width));
        RequirePositive(height, nameof(height));
        return width * height;
    }

    public double DihedralAngleDegrees(double adjacent, double opposite)
    {
        RequirePositive(adjacent, nameof(adjacent));
        RequirePositive(opposite, nameof(opposite));
        return Math.Atan2(opposite, adjacent) * 180 / Math.PI;
    }

    private static SolidMeasurement MeasurePrism(double a, double b, double h)
    {
        RequirePositive(b, nameof(b)); RequirePositive(h, nameof(h));
        var baseArea = a * b;
        return new SolidMeasurement(SolidKind.RectangularPrism, baseArea * h, 2 * (a * b + a * h + b * h), "V=abc; S=2(ab+ac+bc)");
    }

    private static SolidMeasurement MeasurePyramid(double a, double b, double h)
    {
        RequirePositive(b, nameof(b)); RequirePositive(h, nameof(h));
        var baseArea = a * b;
        var slantA = Math.Sqrt(h * h + (b / 2) * (b / 2));
        var slantB = Math.Sqrt(h * h + (a / 2) * (a / 2));
        var lateral = a * slantA + b * slantB;
        return new SolidMeasurement(SolidKind.Pyramid, baseArea * h / 3, baseArea + lateral, "V=Sосн·h/3; S=Sосн+Sбок");
    }

    private static SolidMeasurement MeasureCylinder(double radius, double h)
    {
        RequirePositive(h, nameof(h));
        return new SolidMeasurement(SolidKind.Cylinder, Math.PI * radius * radius * h, 2 * Math.PI * radius * (radius + h), "V=πr²h; S=2πr(r+h)");
    }

    private static SolidMeasurement MeasureCone(double radius, double h)
    {
        RequirePositive(h, nameof(h));
        var slant = Math.Sqrt(radius * radius + h * h);
        return new SolidMeasurement(SolidKind.Cone, Math.PI * radius * radius * h / 3, Math.PI * radius * (radius + slant), "V=πr²h/3; S=πr(r+l)");
    }

    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(name, "Geometry dimensions must be finite and positive.");
    }
}
