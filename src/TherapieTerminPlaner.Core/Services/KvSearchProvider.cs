namespace TherapieTerminPlaner
{
    public class KvSearchProvider : ISearchProvider
    {
        private readonly string _bundesland;

        public string Name => "KV-Register";

        public KvSearchProvider(string bundesland)
        {
            _bundesland = bundesland;
        }

        public virtual Task<SearchProviderResult> SearchAsync(OnlineSearchRequest request, CancellationToken cancellationToken)
        {
            string state = string.IsNullOrWhiteSpace(_bundesland)
                ? "das gewählte Bundesland"
                : _bundesland;

            return Task.FromResult(SearchProviderResult.Warning(
                Name,
                $"Automatische KV-Suche für {state} ist noch nicht implementiert."));
        }
    }

    public class KvBadenWuerttembergProvider : KvSearchProvider { public KvBadenWuerttembergProvider() : base("Baden-Württemberg") { } }
    public class KvBayernProvider : KvSearchProvider { public KvBayernProvider() : base("Bayern") { } }
    public class KvBerlinProvider : KvSearchProvider { public KvBerlinProvider() : base("Berlin") { } }
    public class KvBrandenburgProvider : KvSearchProvider { public KvBrandenburgProvider() : base("Brandenburg") { } }
    public class KvBremenProvider : KvSearchProvider { public KvBremenProvider() : base("Bremen") { } }
    public class KvHamburgProvider : KvSearchProvider { public KvHamburgProvider() : base("Hamburg") { } }
    public class KvHessenProvider : KvSearchProvider { public KvHessenProvider() : base("Hessen") { } }
    public class KvMecklenburgVorpommernProvider : KvSearchProvider { public KvMecklenburgVorpommernProvider() : base("Mecklenburg-Vorpommern") { } }
    public class KvNiedersachsenProvider : KvSearchProvider { public KvNiedersachsenProvider() : base("Niedersachsen") { } }
    public class KvNordrheinProvider : KvSearchProvider { public KvNordrheinProvider() : base("Nordrhein-Westfalen") { } }
    public class KvRheinlandPfalzProvider : KvSearchProvider { public KvRheinlandPfalzProvider() : base("Rheinland-Pfalz") { } }
    public class KvSaarlandProvider : KvSearchProvider { public KvSaarlandProvider() : base("Saarland") { } }
    public class KvSachsenProvider : KvSearchProvider { public KvSachsenProvider() : base("Sachsen") { } }
    public class KvSachsenAnhaltProvider : KvSearchProvider { public KvSachsenAnhaltProvider() : base("Sachsen-Anhalt") { } }
    public class KvSchleswigHolsteinProvider : KvSearchProvider { public KvSchleswigHolsteinProvider() : base("Schleswig-Holstein") { } }
    public class KvThueringenProvider : KvSearchProvider { public KvThueringenProvider() : base("Thüringen") { } }
}
