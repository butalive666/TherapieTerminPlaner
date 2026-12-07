using Avalonia.Controls;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using Mapsui.UI.Avalonia;
using Color = Mapsui.Styles.Color;
using Brush = Mapsui.Styles.Brush;
using Pen = Mapsui.Styles.Pen;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// OpenStreetMap-Karte mit Trefferpunkten und Suchradius (Ersatz für MapHtmlGenerator + WebView2/Leaflet).
    /// </summary>
    internal sealed class CandidateMapView : UserControl
    {
        private readonly MapControl _mapControl = new();
        private readonly MemoryLayer _markers = new("Treffer");
        private readonly MemoryLayer _selection = new("Auswahl");
        private readonly MemoryLayer _radius = new("Umkreis");
        private readonly List<PointFeature> _features = new();

        /// <summary>Index des angeklickten Treffers in der übergebenen Liste.</summary>
        public event Action<int>? MarkerClicked;

        public CandidateMapView()
        {
            Map map = new();
            map.Layers.Add(OpenStreetMap.CreateTileLayer("TherapieTerminPlaner"));
            _radius.Style = new VectorStyle
            {
                Fill = new Brush(new Color(50, 103, 177, 25)),
                Outline = new Pen(new Color(50, 103, 177), 2)
            };
            _markers.Style = new SymbolStyle
            {
                SymbolScale = 0.7,
                Fill = new Brush(new Color(50, 103, 177)),
                Outline = new Pen(Color.White, 2)
            };
            _selection.Style = new SymbolStyle
            {
                SymbolScale = 1.0,
                Fill = new Brush(new Color(220, 70, 50)),
                Outline = new Pen(Color.White, 3)
            };
            map.Layers.Add(_radius);
            map.Layers.Add(_markers);
            map.Layers.Add(_selection);
            map.Tapped += (_, e) =>
            {
                MapInfo info = e.GetMapInfo(new ILayer[] { _markers });
                if (info.Feature is PointFeature feature && feature["index"] is int index)
                {
                    Select(index, center: false);
                    MarkerClicked?.Invoke(index);
                }
            };
            _mapControl.Map = map;
            Content = _mapControl;
            CenterOn(51.1657, 10.4515, 2000);
        }

        public void ShowCandidates(IReadOnlyList<SearchResultCandidate> candidates, double? centerLat, double? centerLon, int radiusKm)
        {
            _features.Clear();
            for (int index = 0; index < candidates.Count; index++)
            {
                SearchResultCandidate candidate = candidates[index];
                if (!candidate.Latitude.HasValue || !candidate.Longitude.HasValue) continue;
                (double x, double y) = SphericalMercator.FromLonLat(candidate.Longitude.Value, candidate.Latitude.Value);
                PointFeature feature = new(x, y);
                feature["index"] = index;
                feature["name"] = candidate.Name;
                _features.Add(feature);
            }
            _markers.Features = _features.ToList();
            _selection.Features = Array.Empty<IFeature>();

            if (centerLat.HasValue && centerLon.HasValue)
            {
                (double cx, double cy) = SphericalMercator.FromLonLat(centerLon.Value, centerLat.Value);
                _radius.Features = radiusKm > 0 ? new[] { CreateCircle(centerLat.Value, centerLon.Value, radiusKm) } : Array.Empty<IFeature>();
                double resolution = radiusKm > 0 ? radiusKm * 1000 * 2.4 / Math.Max(200, Bounds.Height > 0 ? Bounds.Height : 500) : 40;
                _mapControl.Map.Navigator.CenterOnAndZoomTo(new MPoint(cx, cy), Math.Max(resolution, 5));
            }
            else
            {
                _radius.Features = Array.Empty<IFeature>();
                if (_features.Count > 0)
                {
                    MRect extent = _features.Select(f => f.Extent!).Aggregate((a, b) => a.Join(b)).Grow(2000);
                    _mapControl.Map.Navigator.ZoomToBox(extent);
                }
            }
            _mapControl.Map.RefreshData();
            _mapControl.Refresh();
        }

        public void Select(int index, bool center = true)
        {
            PointFeature? feature = _features.FirstOrDefault(f => f["index"] is int i && i == index);
            if (feature == null)
            {
                _selection.Features = Array.Empty<IFeature>();
            }
            else
            {
                PointFeature highlight = new(feature.Point.X, feature.Point.Y);
                _selection.Features = new IFeature[] { highlight };
                if (center) _mapControl.Map.Navigator.CenterOn(feature.Point);
            }
            _mapControl.Map.RefreshData();
            _mapControl.Refresh();
        }

        private void CenterOn(double lat, double lon, double resolution)
        {
            (double x, double y) = SphericalMercator.FromLonLat(lon, lat);
            _mapControl.Map.Navigator.CenterOnAndZoomTo(new MPoint(x, y), resolution);
        }

        /// <summary>Kreis als Polygon in Web-Mercator, aus geografischen Punkten erzeugt.</summary>
        private static IFeature CreateCircle(double lat, double lon, int radiusKm)
        {
            const int segments = 72;
            const double earthRadiusKm = 6371.0;
            double angular = radiusKm / earthRadiusKm;
            double latRad = lat * Math.PI / 180, lonRad = lon * Math.PI / 180;
            var coordinates = new NetTopologySuite.Geometries.Coordinate[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                double bearing = 2 * Math.PI * i / segments;
                double pLat = Math.Asin(Math.Sin(latRad) * Math.Cos(angular) + Math.Cos(latRad) * Math.Sin(angular) * Math.Cos(bearing));
                double pLon = lonRad + Math.Atan2(Math.Sin(bearing) * Math.Sin(angular) * Math.Cos(latRad),
                    Math.Cos(angular) - Math.Sin(latRad) * Math.Sin(pLat));
                (double x, double y) = SphericalMercator.FromLonLat(pLon * 180 / Math.PI, pLat * 180 / Math.PI);
                coordinates[i] = new NetTopologySuite.Geometries.Coordinate(x, y);
            }
            var polygon = new NetTopologySuite.Geometries.GeometryFactory().CreatePolygon(coordinates);
            return new Mapsui.Nts.GeometryFeature(polygon);
        }
    }
}
