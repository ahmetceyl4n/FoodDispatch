using Elastic.Clients.Elasticsearch.Analysis;
using Elastic.Clients.Elasticsearch.IndexManagement;
using Elastic.Clients.Elasticsearch.Mapping;

namespace Restaurant.Api.Infrastructure.Search;

// Restoran arama index'inin tanımı: ayarlar (analyzer) ve mapping (alan tipleri).
// Postgres'teki tablo şemasının karşılığı.
//
// İki ad var (ADR-0013):
//  - Alias ("restaurants"): arama buradan OKUR. Her zaman tam dolu bir index'i gösterir.
//  - CurrentName ("restaurants_v1"): kodun beklediği gerçek index; indexer buraya YAZAR.
// Mapping değişince Version artırılır: açılışta yeni index oluşturulur, Postgres'ten doldurulur,
// alias tek atomik işlemle yeni index'e çevrilir, eskisi silinir. Arama hiçbir an boş dönmez.
internal static class RestaurantSearchIndex
{
    public const string Alias = "restaurants";
    public const int Version = 1;
    public static string CurrentName => $"{Alias}_v{Version}";

    private const string TurkishFolding = "turkish_folding";
    private const string TurkishLowercase = "turkish_lowercase";

    public static CreateIndexRequest CreateRequest(string indexName) => new(indexName)
    {
        Settings = new IndexSettings
        {
            NumberOfShards = 1,   // Veri küçük; tek shard yeter
            NumberOfReplicas = 0, // Lokal tek node: replica'nın konacağı ikinci node yok (yoksa sağlık "yellow" kalır)
            Analysis = new IndexSettingsAnalysis
            {
                TokenFilters = new TokenFilters
                {
                    // Türkçe kurallarıyla küçük harf: "I" → "ı", "İ" → "i" (standart lowercase "I" → "i" yapar)
                    [TurkishLowercase] = new LowercaseTokenFilter { Language = LowercaseTokenFilterLanguages.Turkish },
                },
                Analyzers = new Analyzers
                {
                    // Metni kelimelere böl → Türkçe küçük harf → aksanları at (ö → o, ç → c, ı → i).
                    // Hem indexlerken hem ararken aynı analyzer çalışır: "kofte" ve "KÖFTE" aynı terime düşer.
                    [TurkishFolding] = new CustomAnalyzer
                    {
                        Tokenizer = "standard",
                        Filter = [TurkishLowercase, "asciifolding"],
                    },
                },
            },
        },
        Mappings = new TypeMapping
        {
            // Dokümanda olup burada tanımlı olmayan bir alan gelirse hata ver; tipini Elasticsearch tahmin etmesin.
            Dynamic = DynamicMapping.Strict,
            Properties = new Properties
            {
                ["id"] = new KeywordProperty(),                                // Tam eşleşme, analiz edilmez
                ["name"] = new TextProperty { Analyzer = TurkishFolding },     // Serbest metin araması
                ["menuItems"] = new TextProperty { Analyzer = TurkishFolding },
                ["isOpen"] = new BooleanProperty(),                            // Filtre: sadece açık olanlar
                ["isArchived"] = new BooleanProperty(),
                ["location"] = new GeoPointProperty(),                         // Mesafeye göre sıralama
                ["deliveryZone"] = new GeoShapeProperty(),                     // "Müşteri bölgenin içinde mi?"
            },
        },
    };
}
