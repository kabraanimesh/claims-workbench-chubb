using Claims.Models.Enums;

namespace Claims.Api.Infrastructure.Persistence.Seeding;

/// <summary>Static reference text for realistic demo data.</summary>
internal static class SeedCatalog
{
    public sealed record MarketSeed(string Code, string Name, string Currency, string TimeZone, string Locale, decimal CurrencyFactor);

    public static readonly MarketSeed[] Markets =
    [
        new("GB", "United Kingdom", "GBP", "Europe/London", "en_GB", 1.0m),
        new("IE", "Ireland", "EUR", "Europe/Dublin", "en_IE", 1.2m),
        new("FR", "France", "EUR", "Europe/Paris", "fr", 1.2m),
        new("DE", "Germany", "EUR", "Europe/Berlin", "de", 1.2m),
        new("AU", "Australia", "AUD", "Australia/Sydney", "en_AU", 1.9m),
        new("SG", "Singapore", "SGD", "Asia/Singapore", "en", 1.7m),
    ];

    /// <summary>Supervisors and the markets they cover (first market is their home market).</summary>
    public static readonly (string Username, string[] Markets)[] Supervisors =
    [
        ("sup.uki", ["GB", "IE"]),
        ("sup.continental", ["FR", "DE"]),
        ("sup.apac", ["AU", "SG"]),
    ];

    public static readonly string[] SourceSystems = ["LegacyFNOL", "BrokerPortal", "CustomerPortal", "CallCentre"];

    public static readonly (string Make, string[] Models)[] Vehicles =
    [
        ("Volkswagen", ["Golf", "Polo", "Tiguan", "Passat"]),
        ("Ford", ["Fiesta", "Focus", "Kuga", "Puma"]),
        ("Toyota", ["Corolla", "Yaris", "RAV4", "C-HR"]),
        ("BMW", ["1 Series", "3 Series", "X1", "X3"]),
        ("Renault", ["Clio", "Captur", "Megane"]),
        ("Hyundai", ["i20", "Tucson", "Kona"]),
        ("Tesla", ["Model 3", "Model Y"]),
        ("Mercedes-Benz", ["A-Class", "C-Class", "GLA"]),
    ];

    public static readonly string[] ConstructionTypes = ["Brick", "Timber frame", "Concrete", "Stone", "Steel frame"];

    public static readonly Dictionary<LossCause, string[]> MotorDescriptions = new()
    {
        [LossCause.Collision] =
        [
            "Rear-ended at traffic lights by a third-party vehicle. Damage to rear bumper and boot lid.",
            "Low-speed collision in a supermarket car park; offside front wing and headlight damaged.",
            "Insured vehicle struck a stationary bollard while reversing. Rear sensors and bumper damaged.",
            "Side impact at a roundabout. Third party admitted liability at the scene; photos taken.",
            "Vehicle skidded on wet road and hit the central reservation. Front-end damage, airbags deployed.",
        ],
        [LossCause.Theft] =
        [
            "Vehicle stolen from outside the policyholder's home overnight. Reported to police the next morning.",
            "Break-in through rear window; laptop and personal items taken from the vehicle.",
            "Catalytic converter stolen while parked at the train station.",
        ],
        [LossCause.Fire] = ["Electrical fire in the engine bay shortly after a long motorway journey."],
        [LossCause.Flood] = ["Vehicle submerged in a flash flood on a low-lying road; water reached the dashboard."],
        [LossCause.Storm] = ["Tree branch fell on the parked vehicle during high winds; roof and windscreen damaged."],
        [LossCause.Vandalism] = ["Vehicle keyed along both sides and tyres slashed overnight."],
        [LossCause.Other] = ["Windscreen cracked by a stone chip on the motorway."],
    };

    public static readonly Dictionary<LossCause, string[]> PropertyDescriptions = new()
    {
        [LossCause.EscapeOfWater] =
        [
            "Burst pipe in the upstairs bathroom; water came through the kitchen ceiling.",
            "Washing machine hose failed; laminate flooring and skirting boards damaged.",
            "Leak from the neighbouring flat above; staining and damp to bedroom walls.",
        ],
        [LossCause.Storm] =
        [
            "Storm damage to roof tiles; water ingress into the loft and upstairs bedroom ceiling.",
            "Garden wall and fence collapsed in gale-force winds.",
        ],
        [LossCause.Fire] =
        [
            "Kitchen fire started by an unattended pan; smoke damage throughout the ground floor.",
            "Garage fire spread from a faulty freezer; contents and roof structure affected.",
        ],
        [LossCause.Flood] = ["River burst its banks; ground floor flooded to 40cm, flooring and kitchen units damaged."],
        [LossCause.Theft] = ["Burglary while the policyholder was on holiday; jewellery and electronics taken."],
        [LossCause.Vandalism] = ["Graffiti sprayed on the front of the property and a window smashed."],
        [LossCause.Other] = ["Accidental damage: television knocked off its stand."],
    };

    public static readonly string[] AwaitingInfoReasons =
    [
        "Requested repair estimate from the policyholder.",
        "Awaiting police report reference.",
        "Requested photos of the damage and proof of ownership.",
        "Waiting for third-party insurer details.",
        "Requested plumber's report confirming the cause of the leak.",
    ];

    public static readonly string[] DeclineReasons =
    [
        "Loss falls outside the policy period.",
        "Wear and tear is excluded under the policy terms.",
        "Vehicle was being used for business purposes, not covered under a social, domestic and pleasure policy.",
        "Gradual leak over several months is excluded.",
    ];

    public static readonly string[] Notes =
    [
        "Spoke to the policyholder; they are happy for us to use our approved repairer.",
        "Third-party insurer contacted; awaiting confirmation of liability.",
        "Reviewed photos — damage is consistent with the circumstances described.",
        "Policyholder asked for a courtesy car. Checked cover — included under the policy.",
        "Called the policyholder to explain next steps and expected timelines.",
        "Excess explained to the policyholder; they confirmed they will pay the repairer directly.",
        "Loss adjuster visit booked for next week.",
        "Possible fraud indicators reviewed — none found. Proceeding as normal.",
    ];

    public static readonly (string Subject, string Body)[] OutboundMessages =
    [
        ("New repair instruction", "Please contact the policyholder to arrange an inspection and provide a repair estimate."),
        ("Estimate required", "Could you send your itemised estimate and photos of the damage at your earliest convenience?"),
        ("Estimate approved", "Your estimate has been approved. Please proceed with repairs and keep us updated on progress."),
        ("Parts delay query", "The policyholder has asked for an update on the parts delay. Can you confirm an expected completion date?"),
        ("Invoice request", "Repairs are marked as complete. Please send the final invoice for payment."),
    ];

    public static readonly (string Subject, string Body)[] InboundMessages =
    [
        ("RE: Estimate required", "Estimate attached. Inspection completed, parts ordered pending your approval."),
        ("RE: Parts delay query", "Parts are due Thursday; we expect to complete repairs early next week."),
        ("RE: New repair instruction", "Inspection booked with the policyholder for Monday morning."),
    ];

    public static readonly string[] DeliveryErrors =
    [
        "SMTP 421: Service not available, closing transmission channel",
        "Connection timed out after 30s",
        "SMTP 450: Mailbox temporarily unavailable",
    ];
}
