namespace TherapieTerminPlaner
{
    public class KvProviderFactory
    {
        public ISearchProvider Create(string bundesland)
        {
            return bundesland switch
            {
                "Baden-Württemberg" => new KvBadenWuerttembergProvider(),
                "Bayern" => new KvBayernProvider(),
                "Berlin" => new KvBerlinProvider(),
                "Brandenburg" => new KvBrandenburgProvider(),
                "Bremen" => new KvBremenProvider(),
                "Hamburg" => new KvHamburgProvider(),
                "Hessen" => new KvHessenProvider(),
                "Mecklenburg-Vorpommern" => new KvMecklenburgVorpommernProvider(),
                "Niedersachsen" => new KvNiedersachsenProvider(),
                "Nordrhein-Westfalen" => new KvNordrheinProvider(),
                "Rheinland-Pfalz" => new KvRheinlandPfalzProvider(),
                "Saarland" => new KvSaarlandProvider(),
                "Sachsen" => new KvSachsenProvider(),
                "Sachsen-Anhalt" => new KvSachsenAnhaltProvider(),
                "Schleswig-Holstein" => new KvSchleswigHolsteinProvider(),
                "Thüringen" => new KvThueringenProvider(),
                _ => new KvSearchProvider(bundesland)
            };
        }
    }
}
