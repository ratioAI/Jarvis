// Zeichnet das Haustier zwischen zwei seiner Bilder und setzt es in das Licht des Zimmers.
// Jarvis lädt die übersetzte Datei PetMotion.ps; nach jeder Änderung hier compile-shader.ps1 ausführen.
// Gerechnet wird in Bildpunkten des ersten Bilds und mit Farben, in denen die Deckkraft schon steckt.

sampler2D Here : register(s0);
sampler2D Next : register(s1);
sampler2D Under : register(s2);
sampler2D HereLight : register(s3);
sampler2D NextLight : register(s4);
sampler2D Motion : register(s5);

float4 Area : register(c0);     // gezeichneter Ausschnitt: links, oben, Breite, Höhe
float4 Picture : register(c1);  // Breite und Höhe eines Bilds, dann wie weit das nächste und das untere daneben stehen
float4 Moment : register(c2);   // Fortschritt zum nächsten Bild, Weg beim vollen Ausschlag der Karte, Anteil über dem unteren
float4 Front : register(c3);
float4 Behind : register(c4);
float4 Left : register(c5);
float4 Near : register(c6);

static const float ScreenGamma = 2.2;
static const float Middle = 128.0 / 255.0;
static const float FullSwing = 255.0 / 127.0;
// Ganz verdeckt gilt eine Stelle nie: Fehlt sie auch im anderen Bild, zählt immer noch das nähere.
static const float LeastShare = 0.04;

float4 Look(sampler2D image, float2 at)
{
    float2 uv = at / Picture.xy;
    float2 inside = step(0, uv) * step(uv, 1);
    return tex2Dlod(image, float4(uv, 0, 0)) * inside.x * inside.y;
}

// Vier Stellen je Bildschirmpunkt: Verkleinert flimmerte das feine Fell sonst, sobald es sich bewegt.
float4 LookSoft(sampler2D image, float2 at, float2 spread)
{
    return 0.25 * (Look(image, at - spread) + Look(image, at + spread)
        + Look(image, at + float2(spread.x, -spread.y)) + Look(image, at + float2(-spread.x, spread.y)));
}

float3 FindWay(float2 at)
{
    float3 cell = tex2Dlod(Motion, float4(at / Picture.xy, 0, 0)).rgb;
    return float3((cell.rg - Middle) * FullSwing * Moment.y, cell.b);
}

// Rot, Grün und Blau der Karte: Licht von hinten, von links und aus der Nähe; der Rest kommt von vorn.
float4 Relight(float4 color, sampler2D map, float2 at)
{
    float3 share = tex2Dlod(map, float4(at / Picture.xy, 0, 0)).rgb;
    float sum = share.r + share.g + share.b;
    float whole = max(1, sum);
    float3 light = (Behind.rgb * share.r + Left.rgb * share.g + Near.rgb * share.b + Front.rgb * (whole - sum)) / whole;
    return float4(min(color.a, color.rgb * pow(max(light, 0.000001), 1 / ScreenGamma)), color.a);
}

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 spread = 0.25 * float2(abs(ddx(uv.x)) * Area.z, abs(ddy(uv.y)) * Area.w);
    float2 spot = Area.xy + uv * Area.zw;

    // Die Karte gilt für die Mitte des Wegs. Gesucht ist die Stelle dort, die in diesem Augenblick hier vorbeikommt.
    float2 at = spot - float2(Moment.x * Picture.z, 0);
    float2 middle = at;
    for (int i = 0; i < 4; i++) middle = at + (0.5 - Moment.x) * FindWay(middle).xy;
    float3 way = FindWay(middle);
    // Von hier aus gerechnet und nicht von der Mitte: So ist am Anfang und am Ende genau das jeweilige Bild zu sehen.
    float2 from = at - Moment.x * way.xy, to = at + (1 - Moment.x) * way.xy;

    float later = clamp(way.z, LeastShare, 1 - LeastShare);
    float hereWeight = (1 - Moment.x) * (1 - later), nextWeight = Moment.x * later;
    float4 color = (Relight(LookSoft(Here, from, spread), HereLight, from) * hereWeight
        + Relight(LookSoft(Next, to, spread), NextLight, to) * nextWeight) / (hereWeight + nextWeight);

    float2 below = spot - float2(Picture.w, 0);
    return lerp(Relight(LookSoft(Under, below, spread), HereLight, spot), color, Moment.z);
}
