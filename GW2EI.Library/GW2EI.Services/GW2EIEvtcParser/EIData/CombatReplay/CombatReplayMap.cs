using System.Numerics;

namespace GW2EIEvtcParser.EIData;

#pragma warning disable CA1815 // Override equals and operator equals on value types
public struct Bounds2D<T> where T : INumber<T>
#pragma warning restore CA1815 // Override equals and operator equals on value types
{
    public T MinX;
    public T MaxX;
    public T MinY;
    public T MaxY;
    public readonly T Width => MaxX - MinX;
    public readonly T Height => MaxY - MinY;
    public Bounds2D(T minX, T minY, T maxX, T maxY)
    {
        MinX = minX;
        MinY = minY;

        MaxX = maxX;
        MaxY = maxY;
    }
    public Bounds2D(T maxX, T maxY)
    {
        MinY = T.Zero;
        MinX = T.Zero;

        MaxX = maxX;
        MaxY = maxY;
    }
}

public class CombatReplayMap
{
    private const int MinSignificantDigits = 3;
    private const int MaxSignificantDigits = 12;
    private const double MaxDimensionInches = 45000.0;

    private static int GetSignificantDigits(Bounds2D<double> bounds)
    {
        double maxSpanInch = Math.Max(Math.Abs(bounds.Width), Math.Abs(bounds.Height));
        if (!double.IsFinite(maxSpanInch) || maxSpanInch <= 0)
        {
            return MinSignificantDigits;
        }

        double t = Math.Clamp(maxSpanInch / MaxDimensionInches, 0.0, 1.0);
        double digits = MinSignificantDigits + t * (MaxSignificantDigits - MinSignificantDigits);
        return (int)Math.Round(digits, MidpointRounding.AwayFromZero);
    }

    private readonly int _significantDigits;

    private Bounds2D<int> _pixelSize;
    private Bounds2D<double> _rectInMap;
    public float Width => (float)_rectInMap.Width;

    public float Height => (float)_rectInMap.Height;
    public float MinX => (float)_rectInMap.MinX;

    public float MinY => (float)_rectInMap.MinY;
    public float MaxX => (float)_rectInMap.MaxX;

    public float MaxY => (float)_rectInMap.MaxY;

    public class CombatReplayMapViewpoint
    {
        public readonly double XTranslatePercent;
        public readonly double YTranslatePercent;
        public readonly double Scale;
        public readonly long EncounterID;

        internal CombatReplayMapViewpoint(double xTranslatePercent, double yTranslatePercent, double scale, long encounterID)
        {
            XTranslatePercent = xTranslatePercent;
            YTranslatePercent = yTranslatePercent;
            Scale = scale;
            EncounterID = encounterID;
        }
    }

    private readonly List<CombatReplayMapViewpoint> _defaultViewpoints = [];
    public IReadOnlyList<CombatReplayMapViewpoint>? DefaultViewpoints => _defaultViewpoints.Count > 0 ? _defaultViewpoints : null;

    private readonly Bounds2D<int> _mapRect;
    private readonly Bounds2D<int> _continentRect;

    /// <summary>
    ///
    /// </summary>
    /// <param name="link">Url to the image</param>
    /// <param name="urlPixelSize">Width and Height of the image in pixel</param>
    /// <param name="rectInMap">The map rectangle region corresponding to the image in map coordinates</param>
    internal CombatReplayMap(Bounds2D<int> urlPixelSize, Bounds2D<double> rectInMap)
    {
        if (urlPixelSize.Width <= 0 || urlPixelSize.Height <= 0)
        {
            throw new InvalidDataException("Width and height must be strictly positive in CombatReplay map");
        }
        _pixelSize = urlPixelSize;
        _rectInMap = rectInMap;
        _significantDigits = GetSignificantDigits(rectInMap);
#if DEBUG
        if (rectInMap.Height != 0)
        {
            // Aspect ratio deviation check
            var pixelRatio = urlPixelSize.Height * 1.0 / urlPixelSize.Width;
            var inchRatio = rectInMap.Height * 1.0 / rectInMap.Width;
            if (Math.Abs((pixelRatio - inchRatio) / pixelRatio - 1) > 1e3)
            {
                throw new InvalidDataException("Important aspect ratio mismatch on CombatReplay Map");
            }
        }
#endif
    }

    /// <summary>
    /// Constructor with continentRect and mapRect. Use this contructor if you need to convert continent coordinates to map coordinates
    /// </summary>
    /// <param name="link">Url to the image</param>
    /// <param name="urlPixelSize">Width and Height of the image in pixel</param>
    /// <param name="rectInMap">The map rectangle region corresponding to the image in map coordinates</param>
    /// <param name="mapRect">The full map rectangle region</param>
    /// <param name="continentRect">The continent rectangle region corresponding to the image in map coordinates</param>
    internal CombatReplayMap(Bounds2D<int> urlPixelSize, Bounds2D<double> rectInMap, Bounds2D<int> mapRect, Bounds2D<int> continentRect) : this(urlPixelSize, rectInMap)
    {
        _mapRect = mapRect;
        _continentRect = continentRect;
    }

    private int _mapWidth => _mapRect.Width;
    private int _mapHeight => _mapRect.Height;
    private int _continentWidth => _continentRect.Width;
    private int _continentHeight => _continentRect.Height;

    internal Vector3 ContinentCoordToMapCoord(Vector3 iPos)
    {
        if (_mapWidth == 0 || _continentWidth == 0 || _continentHeight == 0 || _mapHeight == 0)
        {
            throw new InvalidOperationException("Missing continent data in CombatReplay map for conversion");
        }
        // Continent rect is Y down, map rect is Y up
        return new Vector3(
            (iPos.X - _continentRect.MinX) / _continentWidth * _mapWidth + _mapRect.MinX,
            (-iPos.Y + _continentRect.MaxY) / _continentHeight * _mapHeight - _mapRect.MaxY,
            iPos.Z);
    }

    public Bounds2D<int> GetPixelMapSize()
    {
        double ratio = (double)_pixelSize.Width / _pixelSize.Height;
        const int pixelSize = 750;
        if (ratio > 1.0)
        {
            return new(pixelSize, (int)Math.Round(pixelSize / ratio));
        }
        else if (ratio < 1.0)
        {
            return new((int)Math.Round(ratio * pixelSize), pixelSize);
        }
        else
        {
            return new(pixelSize, pixelSize);
        }
    }
    internal void AddDefaultViewpoint(double xTranslatePercent, double yTranslatePercent, double scale, long encounterID)
    {
        _defaultViewpoints.Add(new CombatReplayMapViewpoint(xTranslatePercent, yTranslatePercent, scale, encounterID));
    }
#if DEBUG
    internal void ComputeBoundingBox(ParsedEvtcLog log, long start, long end)
    {
        if (log.CanCombatReplay && _rectInMap.MinX == _rectInMap.MaxX)
        {
            _rectInMap.MinX = double.MaxValue;
            _rectInMap.MinY = int.MaxValue;
            _rectInMap.MaxX = int.MinValue;
            _rectInMap.MaxY = int.MinValue;
            foreach (Player p in log.PlayerList)
            {
                if (!p.HasCombatReplayPositions(log))
                {
                    continue;
                }
                var pos = p.GetCombatReplayPolledPositions(log).Where(x => x.Time >= start && x.Time <= end).ToList();
                if (pos.Count != 0)
                {
                    _rectInMap.MinX = Math.Min(Math.Floor(pos.Min(x => x.XYZ.X)) - 250, _rectInMap.MinX);
                    _rectInMap.MinY = Math.Min(Math.Floor(pos.Min(x => x.XYZ.Y)) - 250, _rectInMap.MinY);
                    _rectInMap.MaxX = Math.Max(Math.Floor(pos.Max(x => x.XYZ.X)) + 250, _rectInMap.MaxX);
                    _rectInMap.MaxY = Math.Max(Math.Floor(pos.Max(x => x.XYZ.Y)) + 250, _rectInMap.MaxY);
                }
            }
            FixAspectRatio();
        }
    }
#endif
    internal void ComputeBoundingBox(ParsedEvtcLog log)
    {
        if (log.CanCombatReplay && _rectInMap.MinX == _rectInMap.MaxX)
        {
            _rectInMap.MinX = int.MaxValue;
            _rectInMap.MinY = int.MaxValue;
            _rectInMap.MaxX = int.MinValue;
            _rectInMap.MaxY = int.MinValue;
            foreach (Player p in log.PlayerList)
            {
                if (!p.HasCombatReplayPositions(log))
                {
                    continue;
                }
                var pos = p.GetCombatReplayPolledPositions(log);
                _rectInMap.MinX = Math.Min(Math.Floor(pos.Min(x => x.XYZ.X)) - 250, _rectInMap.MinX);
                _rectInMap.MinY = Math.Min(Math.Floor(pos.Min(x => x.XYZ.Y)) - 250, _rectInMap.MinY);
                _rectInMap.MaxX = Math.Max(Math.Floor(pos.Max(x => x.XYZ.X)) + 250, _rectInMap.MaxX);
                _rectInMap.MaxY = Math.Max(Math.Floor(pos.Max(x => x.XYZ.Y)) + 250, _rectInMap.MaxY);
            }
            FixAspectRatio();
        }
    }

    internal void FixAspectRatio()
    {
        var width = _rectInMap.MaxX - _rectInMap.MinX;
        var height = _rectInMap.MaxY - _rectInMap.MinY;
        var pad = Math.Abs(width - height) / 2.0;
        if (width > height)
        {
            _rectInMap.MinY -= pad;
            _rectInMap.MaxY += pad;
        }
        else if (height > width)
        {
            _rectInMap.MinX -= pad;
            _rectInMap.MaxX += pad;
        }
    }

    internal Vector2 GetMapCoordRounded(float realX, float realY)
    {
        var pixelMapSize = GetPixelMapSize();
        double scaleX = (double)pixelMapSize.Width / _pixelSize.Width;
        double scaleY = (double)pixelMapSize.Height / _pixelSize.Height;
        double x = (realX - _rectInMap.MinX) / (_rectInMap.MaxX - _rectInMap.MinX);
        double y = (realY - _rectInMap.MinY) / (_rectInMap.MaxY - _rectInMap.MinY);
        if (Double.IsNaN(x) || Double.IsNaN(y) || Double.IsInfinity(x) || Double.IsInfinity(y))
        {
            throw new InvalidOperationException("Positions are NaN");
        }
        return new(
            (float)Math.Round(scaleX * _pixelSize.Width * x, _significantDigits),
            // Canvas is Y down
            (float)Math.Round(scaleY * (_pixelSize.Height - _pixelSize.Height * y), _significantDigits)
        );
    }
    internal Vector2 GetMapCoordRounded(in Vector2 realPos) => GetMapCoordRounded(realPos.X, realPos.Y);

    public float GetInchToPixel()
    {
        float ratio = (float)(_rectInMap.MaxX - _rectInMap.MinX) / GetPixelMapSize().Width;
        return (float)Math.Round(1.0f / ratio, _significantDigits);
    }

    internal CombatReplayMap Translate(double x, double y)
    {
        _rectInMap.MaxX -= x;
        _rectInMap.MinX -= x;
        _rectInMap.MaxY -= y;
        _rectInMap.MinY -= y;
        return this;
    }

    internal CombatReplayMap Scale(double scale)
    {
        double centerX = (_rectInMap.MaxX + _rectInMap.MinX) / 2.0;
        double halfWidth = scale * (_rectInMap.MaxX - centerX);
        double centerY = (_rectInMap.MaxY + _rectInMap.MinY) / 2.0;
        double halfHeigth = scale * (_rectInMap.MaxY - centerY);
        _rectInMap.MaxX = centerX + halfWidth;
        _rectInMap.MaxY = centerY + halfHeigth;
        _rectInMap.MinX = centerX - halfWidth;
        _rectInMap.MinY = centerY - halfHeigth;
        return this;
    }

    internal CombatReplayMap AdjustForAspectRatio()
    {
        double ratio = (double)_pixelSize.Width / _pixelSize.Height;
        double centerY = (_rectInMap.MaxY + _rectInMap.MinY) / 2.0;
        double halfHeigth = (_rectInMap.MaxY - centerY);
        double centerX = (_rectInMap.MaxX + _rectInMap.MinX) / 2.0;
        double halfWidth = ratio * halfHeigth;
        _rectInMap.MaxX = centerX + halfWidth;
        _rectInMap.MaxY = centerY + halfHeigth;
        _rectInMap.MinX = centerX - halfWidth;
        _rectInMap.MinY = centerY - halfHeigth;
        return this;
    }

    internal static CombatReplayMap CreateSquareMapFrom(CombatReplayMap other)
    {
        if (other._pixelSize.Width == other._pixelSize.Height)
        {
            return other;
        }
        if (other._pixelSize.Width > other._pixelSize.Height)
        {
            var height = other._pixelSize.Width;
            var ratio = (double)other._pixelSize.Width / other._pixelSize.Height;
            var centerY = (other._rectInMap.MinY + other._rectInMap.MaxY) / 2.0;
            var minY = (other._rectInMap.MinY - centerY) * ratio + centerY;
            var maxY = (other._rectInMap.MaxY - centerY) * ratio + centerY;
            return new CombatReplayMap(new(other._pixelSize.Width, height), new(other._rectInMap.MinX, minY, other._rectInMap.MaxX, maxY));
        }
        else
        {
            var width = other._pixelSize.Height;
            var ratio = (double)other._pixelSize.Height / other._pixelSize.Width;
            var centerX = (other._rectInMap.MinX + other._rectInMap.MaxX) / 2.0;
            var minX = (other._rectInMap.MinX - centerX) * ratio + centerX;
            var maxX = (other._rectInMap.MaxX - centerX) * ratio + centerX;
            return new CombatReplayMap(new(width, other._pixelSize.Height), new(minX, other._rectInMap.MinY, maxX, other._rectInMap.MaxY));
        }
    }
#if DEBUG
    /// <summary>
    /// Solves a system, returns a inch bounds2D for a given pixel bounds and pixel points + resulting inch points
    /// Linear least-squares method
    /// u_i = (xPix_i - xMinPix) / (xMaxPix - xMinPix), xInch_i = (1 - u_i) * xMinPix + u_i * xMaxPix
    /// v_i = (yPix_i - yMinPix) / (yMaxPix - yMinPix), yInch_i = (1 - v_i) * yMinPix + v_i * yMaxPix
    /// </summary>
    /// <param name="pixelBounds"></param>
    /// <param name="pixelPoints"></param>
    /// <param name="inchPoints"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    internal static Bounds2D<double> SolveInchBounds(
        Bounds2D<int> pixelBounds,
        ReadOnlySpan<Vector2> pixelPoints,
        ReadOnlySpan<Vector2> inchPoints)
    {
        // Input checks
        if (pixelPoints.Length != inchPoints.Length || pixelPoints.Length < 2)
        {
            throw new ArgumentException("Provide at least 2 matching pixel and inch points.");
        }

        if (Math.Abs(pixelBounds.Width) < 1e-12 || Math.Abs(pixelBounds.Height) < 1e-12)
        {
            throw new ArgumentException("Pixel bounds must have non-zero width and height.");
        }

        // Accumulate normal equations for X: [1 - u, u] * [xMinInch, xMaxInch]^T = xInch
        double a00x = 0, a01x = 0, a11x = 0, b0x = 0, b1x = 0;

        // Accumulate normal equations for Y: [1 - v, v] * [yMinInch, yMaxInch]^T = yInch
        double a00y = 0, a01y = 0, a11y = 0, b0y = 0, b1y = 0;

        for (int i = 0; i < pixelPoints.Length; i++)
        {
            double u = (pixelPoints[i].X - pixelBounds.MinX) / pixelBounds.Width;
            double oneMinusU = 1.0 - u;
            double xInch = inchPoints[i].X;

            a00x += oneMinusU * oneMinusU;
            a01x += oneMinusU * u;
            a11x += u * u;
            b0x += oneMinusU * xInch;
            b1x += u * xInch;

            double v = (pixelPoints[i].Y - pixelBounds.MinY) / pixelBounds.Height;
            double oneMinusV = 1.0 - v;
            double yInch = inchPoints[i].Y;

            a00y += oneMinusV * oneMinusV;
            a01y += oneMinusV * v;
            a11y += v * v;
            b0y += oneMinusV * yInch;
            b1y += v * yInch;
        }

        var (xMinInch, xMaxInch) = Solve2x2(
            a00x, a01x, a01x, a11x, b0x, b1x);

        var (yMinInch, yMaxInch) = Solve2x2(
            a00y, a01y, a01y, a11y, b0y, b1y);

        return new Bounds2D<double>(xMinInch, yMinInch, xMaxInch, yMaxInch);
    }

    private static (double s, double t) Solve2x2(
        double a00, double a01,
        double a10, double a11,
        double b0, double b1)
    {
        double det = a00 * a11 - a01 * a10;
        if (Math.Abs(det) < 1e-18)
        {
            throw new InvalidOperationException("System is singular: Input points do not form an axis properly");
        }

        double s = (b0 * a11 - a01 * b1) / det;
        double t = (a00 * b1 - b0 * a10) / det;
        return (s, t);
    }
#endif
}
