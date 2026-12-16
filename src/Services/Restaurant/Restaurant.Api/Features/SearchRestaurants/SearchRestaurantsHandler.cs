using BuildingBlocks.Domain;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Search;
using Elastic.Clients.Elasticsearch.QueryDsl;
using MediatR;
using Restaurant.Api.Infrastructure.Search;
using Restaurant.Api.Spatial;
using Result = BuildingBlocks.Domain.Result; // Elastic'in de Result tipi var

namespace Restaurant.Api.Features.SearchRestaurants;

internal sealed partial class SearchRestaurantsHandler(ElasticsearchClient elastic, ILogger<SearchRestaurantsHandler> logger)
    : IRequestHandler<SearchRestaurantsQuery, Result<SearchRestaurantsResponse>>
{
    public async Task<Result<SearchRestaurantsResponse>> Handle(
        SearchRestaurantsQuery query, CancellationToken cancellationToken)
    {
        var text = query.Q?.Trim();
        var hasText = !string.IsNullOrEmpty(text);

        var request = new SearchRequest(RestaurantSearchIndex.Alias) // Alias'tan oku: reindex sırasında da dolu index
        {
            From = (query.Page - 1) * query.PageSize,
            Size = query.PageSize,
            // Dokümanın tamamını değil, cevap için gerekenleri getir (teslimat bölgesi poligonu büyük).
            Source = new SourceConfig(new SourceFilter { Includes = Fields.FromStrings(["id", "name", "location"]) }),
            Query = new BoolQuery
            {
                // filter: evet/hayır elemesi. Puana katılmaz, Elasticsearch sonucunu cache'leyebilir.
                Filter =
                [
                    new TermQuery { Field = "isOpen", Value = true },
                    new TermQuery { Field = "isArchived", Value = false },
                    DeliversTo(query.Latitude, query.Longitude),
                ],
                // should + minimum 1: metin varsa adı ya da menüsü uymalı. Puan kademeli ve sabit:
                // adı uyan 3, menüsü uyan 1, ikisi birden 4. Eşit puanda mesafe belirler.
                Should = hasText ? [Matches("name", text!, boost: 3), Matches("menuItems", text!, boost: 1)] : null,
                MinimumShouldMatch = hasText ? 1 : null,
            },
            // Metin varsa önce puan, eşitse yakın olan; metin yoksa sadece mesafe.
            Sort = hasText ? [ByScore(), ByDistance(query.Latitude, query.Longitude)] : [ByDistance(query.Latitude, query.Longitude)],
        };

        var response = await elastic.SearchAsync<SearchHit>(request, cancellationToken);

        if (!response.IsValidResponse)
            return Failure(response);

        IReadOnlyList<RestaurantSearchResult> items = response.Hits
            .Select(h => h.Source!)
            .Select(r => new RestaurantSearchResult(
                r.Id, r.Name, r.Location.Lat, r.Location.Lon,
                (int)Math.Round(Wgs84.DistanceMeters(query.Latitude, query.Longitude, r.Location.Lat, r.Location.Lon))))
            .ToList();

        return Result.Success(new SearchRestaurantsResponse(items, response.Total, query.Page, query.PageSize));
    }

    // Alan metne uyuyorsa sabit puan (boost), uymuyorsa 0. Uyup uymadığına iki yoldan bakılır:
    //  - Fuzzy: yazım hatası. "lahmcun" → "lahmacun". AUTO: 1-2 harf 0, 3-5 harf 1, daha uzun 2 harf fark.
    //  - Önek: son kelime önek sayılır. "kofte" → "Köftecisi". Fuzzy bunu yakalamaz: index'te kelime
    //    bütün saklanır ("koftecisi"), "kofte" ile arasında 4 harf fark var.
    // Neden sabit puan: Elasticsearch'ün varsayılan puanı (BM25) kelimenin index'in tamamında ne kadar
    // nadir olduğuna da bakar; index'teki diğer restoranlar değişince "adı uyan önce" kuralı bozulabilir.
    private static Query Matches(string field, string text, float boost) => new ConstantScoreQuery
    {
        Boost = boost,
        Filter = new BoolQuery
        {
            Should =
            [
                new MatchQuery { Field = field, Query = text, Fuzziness = new Fuzziness("AUTO") },
                new MatchBoolPrefixQuery { Field = field, Query = text },
            ],
            MinimumShouldMatch = 1,
        },
    };

    // Müşterinin noktası restoranın teslimat bölgesinin içinde mi? (Postgres'teki ST_Contains'in karşılığı)
    private static Query DeliversTo(double latitude, double longitude) => new GeoShapeQuery
    {
        Field = "deliveryZone",
        Shape = new GeoShapeFieldQuery
        {
            Shape = new { type = "Point", coordinates = new[] { longitude, latitude } }, // GeoJSON: [boylam, enlem]
            Relation = GeoShapeRelation.Intersects,
        },
    };

    private static SortOptions ByScore() => new() { Score = new ScoreSort { Order = SortOrder.Desc } };

    private static SortOptions ByDistance(double latitude, double longitude) => new()
    {
        GeoDistance = new GeoDistanceSort
        {
            Field = "location",
            Location = [GeoLocation.LatitudeLongitude(new LatLonGeoLocation { Lat = latitude, Lon = longitude })],
            Order = SortOrder.Asc,
        },
    };

    private Result<SearchRestaurantsResponse> Failure(SearchResponse<SearchHit> response)
    {
        var status = response.ApiCallDetails.HttpStatusCode;

        // Cevap yok / meşgul / sunucu hatası / index henüz yok (ilk açılışta indexer dolduruyor): geçici durum.
        if (status is null or 404 or 429 or >= 500)
        {
            LogSearchUnavailable(logger, status);
            return Result.Failure<SearchRestaurantsResponse>(
                Error.Unavailable("Search.Unavailable", "Arama şu an kullanılamıyor. Biraz sonra tekrar deneyin."));
        }

        // Diğer 4xx: sorguyu biz yanlış kurmuşuz; kullanıcının değil bizim hatamız.
        LogSearchRejected(logger, status.Value, response.DebugInformation);
        return Result.Failure<SearchRestaurantsResponse>(Error.Failure("Search.Failed", "Arama yapılamadı."));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Elasticsearch'e ulaşılamadı, arama 503 döndü (HTTP {Status})")]
    private static partial void LogSearchUnavailable(ILogger logger, int? status);

    [LoggerMessage(Level = LogLevel.Error, Message = "Elasticsearch arama sorgusunu reddetti (HTTP {Status}): {Details}")]
    private static partial void LogSearchRejected(ILogger logger, int status, string details);

    // Elasticsearch'ten okunan kısım (SourceFilter ile sadece bu alanlar gelir).
    private sealed record SearchHit(Guid Id, string Name, GeoPointDocument Location);
}
