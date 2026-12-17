using System.ComponentModel.DataAnnotations;

namespace Oip.Base.Controllers.Api;

/// <summary>
/// Site-wide CSS, JavaScript, favicon, and logo.
/// </summary>
public class SiteCustomization
{
    internal const int MaxFaviconBytes = 256 * 1024;
    internal const int MaxLogoBytes = 256 * 1024;

    /// <summary>
    /// Contents of the custom stylesheet. An empty string clears the stylesheet.
    /// </summary>
    [Required(AllowEmptyStrings = true), MaxLength(512 * 1024)]
    public required string Css { get; init; }

    /// <summary>
    /// Contents of the custom script. An empty string clears the script.
    /// </summary>
    [Required(AllowEmptyStrings = true), MaxLength(512 * 1024)]
    public required string JavaScript { get; init; }

    /// <summary>
    /// Base64-encoded PNG, ICO, or static SVG image. A null value selects the default favicon.
    /// </summary>
    [MaxLength((MaxFaviconBytes + 2) / 3 * 4)]
    public string? FaviconBase64 { get; init; }

    /// <summary>
    /// Base64-encoded PNG or SVG. A null value restores the original logo.
    /// </summary>
    [MaxLength((MaxLogoBytes + 2) / 3 * 4)]
    public required string? LogoBase64 { get; init; }

    /// <summary>
    /// Published theme choices. Omit to preserve the palette when updating other assets.
    /// </summary>
    public SitePalette? Palette { get; init; }
}

/// <summary>
/// Identifiers from the application's theme catalog. Null selects the application default.
/// </summary>
public class SitePalette
{
    [MaxLength(128)]
    public string? Preset { get; init; }

    [MaxLength(128)]
    public string? Primary { get; init; }

    [MaxLength(128)]
    public string? Surface { get; init; }
}
