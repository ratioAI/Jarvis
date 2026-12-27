// Zeichnet das Haustier zwischen zwei seiner Bilder und setzt es in das Licht des Zimmers.
// Jarvis lädt die übersetzte Datei PetMotion.ps; nach jeder Änderung hier compile-shader.ps1 ausführen.
// Gerechnet wird in Bildpunkten des ersten Bilds und mit Farben, in denen die Deckkraft schon steckt.

sampler2D Here : register(s0);
sampler2D Next : register(s1);
sampler2D Under : register(s2);
sampler2D HereLight : register(s3);
sampler2D NextLight : register(s4);
sampler2D Motion : register(s5);
sampler2D MotionBefore : register(s6);
sampler2D MotionAfter : register(s7);

float4 Area : register(c0);     // gezeichneter Ausschnitt: links, oben, Breite, Höhe
float4 Picture : register(c1);  // Breite und Höhe eines Bilds, dann wie weit das nächste und das untere daneben stehen
float4 Moment : register(c2);   // Fortschritt zum nächsten Bild, Weg beim vollen Ausschlag der Karte, Anteil über dem unteren
float4 Front : register(c3);
float4 Behind : register(c4);
float4 Left : register(c5);
float4 Near : register(c6);
float4 Around : register(c7);   // voller Ausschlag der Karten davor und danach (unter 0: unbekannt), dann wie weit es dabei rückt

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

// Der Weg an einer Stelle der Karte und im dritten Wert, welches der beiden Bilder sie besser zeigt.
float3 Swing(sampler2D map, float2 at, float range)
{
    float3 cell = tex2Dlod(map, float4(at / Picture.xy, 0, 0)).rgb;
    return float3((cell.rg - Middle) * FullSwing * range, cell.b);
}

float3 FindWay(float2 at)
{
    return Swing(Motion, at, Moment.y);
}

// Das Tempo an einem Bild aus dem Weg davor und dem danach. Wo es steht oder umkehrt, ist es 0: So schwingt nichts über.
float2 Meet(float2 before, float2 after)
{
    float2 both = before * after;
    return step(0.0001, both) * 2 * both / (abs(before + after) + 0.0001) * sign(before);
}

// Wie weit eine Stelle in diesem Augenblick neben der geraden Strecke liegt, damit ihr Tempo an keinem Bild springt.
float2 Bend(float2 start, float2 way)
{
    float2 full = way + float2(Picture.z, 0), goal = start + way;
    float2 before = Swing(MotionBefore, start, Around.x).xy, after = Swing(MotionAfter, goal, Around.y).xy;
    before = Swing(MotionBefore, start - 0.5 * before, Around.x).xy + float2(Around.z, 0);
    after = Swing(MotionAfter, goal + 0.5 * after, Around.y).xy + float2(Around.w, 0);
    float2 first = Meet(Around.x < 0 ? full : before, full), last = Meet(full, Around.y < 0 ? full : after);
    float done = Moment.x, left = 1 - done;
    return done * left * (left * first - done * last + (done - left) * full);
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
    at -= Bend(at - Moment.x * way.xy, way.xy);
    way = FindWay(at + (0.5 - Moment.x) * way.xy);
    // Von hier aus gerechnet und nicht von der Mitte: So ist am Anfang und am Ende genau das jeweilige Bild zu sehen.
    float2 from = at - Moment.x * way.xy, to = at + (1 - Moment.x) * way.xy;

    float later = clamp(way.z, LeastShare, 1 - LeastShare);
    float hereWeight = (1 - Moment.x) * (1 - later), nextWeight = Moment.x * later;
    float4 color = (Relight(LookSoft(Here, from, spread), HereLight, from) * hereWeight
        + Relight(LookSoft(Next, to, spread), NextLight, to) * nextWeight) / (hereWeight + nextWeight);

    float2 below = spot - float2(Picture.w, 0);
    return lerp(Relight(LookSoft(Under, below, spread), HereLight, spot), color, Moment.z);
}
