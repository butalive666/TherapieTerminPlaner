using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace TherapieTerminPlaner
{
    public class MapHtmlGenerator
    {
        public string Generate(
            IEnumerable<SearchResultCandidate> candidates,
            double? centerLatitude,
            double? centerLongitude,
            int radiusKm)
        {
            List<SearchResultCandidate> allCandidates = candidates.ToList();
            List<SearchResultCandidate> markerCandidates = allCandidates
                .Where(candidate => candidate.Latitude.HasValue && candidate.Longitude.HasValue)
                .ToList();

            double lat = centerLatitude ?? markerCandidates.FirstOrDefault()?.Latitude ?? 51.1657;
            double lon = centerLongitude ?? markerCandidates.FirstOrDefault()?.Longitude ?? 10.4515;

            StringBuilder markersScript = new();

            for (int index = 0; index < allCandidates.Count; index++)
            {
                SearchResultCandidate candidate = allCandidates[index];

                if (!candidate.Latitude.HasValue || !candidate.Longitude.HasValue)
                {
                    continue;
                }

                string popupHtml = BuildPopupHtml(candidate);

                markersScript.AppendLine(
                    "addMarker(" +
                    JsonSerializer.Serialize(index) + "," +
                    candidate.Latitude!.Value.ToString(CultureInfo.InvariantCulture) + "," +
                    candidate.Longitude!.Value.ToString(CultureInfo.InvariantCulture) + "," +
                    JsonSerializer.Serialize(candidate.Name) + "," +
                    JsonSerializer.Serialize(popupHtml) +
                    ");");
            }

            string centerLat = lat.ToString(CultureInfo.InvariantCulture);
            string centerLon = lon.ToString(CultureInfo.InvariantCulture);
            string radiusCircleScript = radiusKm > 0
                ? $$"""
                    L.circle([{{centerLat}}, {{centerLon}}], {
                      radius: {{(radiusKm * 1000).ToString(CultureInfo.InvariantCulture)}},
                      color: '#3267b1',
                      weight: 1,
                      fillOpacity: 0.04
                    }).addTo(map);
                    """
                : "";

            return $$"""
<!doctype html>
<html>
<head>
  <meta charset="utf-8">
  <meta http-equiv="X-UA-Compatible" content="IE=edge">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <link rel="stylesheet" href="https://unpkg.com/leaflet@1.9.4/dist/leaflet.css">
  <style>
    html, body, #map { height: 100%; margin: 0; padding: 0; }
    body { font-family: Segoe UI, Arial, sans-serif; }
    .popup { min-width: 220px; }
    .popup b { display: block; margin-bottom: 4px; }
  </style>
</head>
<body>
  <div id="map"></div>
  <script src="https://unpkg.com/leaflet@1.9.4/dist/leaflet.js"></script>
  <script>
    const map = L.map('map').setView([{{centerLat}}, {{centerLon}}], 11);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap-Mitwirkende'
    }).addTo(map);

    const markers = [];
    const normalIcon = L.icon({
      iconUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
      shadowUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
      iconAnchor: [12, 41],
      popupAnchor: [1, -34]
    });

    function addMarker(index, lat, lon, title, popupHtml) {
      const marker = L.marker([lat, lon], { title, icon: normalIcon }).addTo(map);
      marker.bindPopup(popupHtml);
      marker.on('click', () => {
        if (window.chrome && window.chrome.webview) {
          window.chrome.webview.postMessage({ type: 'marker-click', index });
        }
      });
      markers[index] = marker;
    }

    function focusMarker(index) {
      const marker = markers[index];
      if (!marker) return;
      map.setView(marker.getLatLng(), Math.max(map.getZoom(), 14));
      marker.openPopup();
    }

    {{radiusCircleScript}}

    {{markersScript}}
  </script>
</body>
</html>
""";
        }

        private static string BuildPopupHtml(SearchResultCandidate candidate)
        {
            StringBuilder builder = new();
            builder.Append("<div class='popup'>");
            builder.Append("<b>").Append(WebUtility.HtmlEncode(candidate.Name)).Append("</b>");
            AppendLine(builder, candidate.Typ);
            AppendLine(builder, BuildAddress(candidate));
            AppendLine(builder, candidate.DistanceText);
            AppendLine(builder, "Quellen: " + candidate.SourcesText);
            AppendLine(builder, candidate.EmailDisplay);
            AppendLine(builder, candidate.Telefon);

            if (!string.IsNullOrWhiteSpace(candidate.Website))
            {
                string website = WebUtility.HtmlEncode(candidate.Website);
                builder.Append("<div><a href='").Append(website).Append("'>").Append(website).Append("</a></div>");
            }

            builder.Append("</div>");
            return builder.ToString();
        }

        private static void AppendLine(StringBuilder builder, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                builder.Append("<div>").Append(WebUtility.HtmlEncode(value)).Append("</div>");
            }
        }

        private static string BuildAddress(SearchResultCandidate candidate)
        {
            return string.Join(" ", new[]
            {
                candidate.Strasse,
                candidate.PLZ,
                candidate.Ort
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }
    }
}
