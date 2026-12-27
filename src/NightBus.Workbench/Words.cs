using System.Globalization;
using System.Text.RegularExpressions;

namespace NightBus.Workbench;

/// <summary>Something that is wrong, in both languages, and where: metres along the street, or a line of a file.</summary>
public sealed record Word(string En, string Zh, float? S = null, int? Line = null, string? File = null);

/// <summary>
/// The checks speak English, because they are also read in a terminal. Here is what they say in Chinese. A sentence without an entry
/// stays English: that is no mistake, but <c>WorkbenchTests</c> names those it comes across.
/// </summary>
public static partial class Words
{
    public static Word Of(string text, string? file = null)
    {
        string en = text; string? scene = null; float? s = null; int? line = null;
        if (Regex.Match(text, @"^script\.txt: (.+)$", RegexOptions.Singleline) is { Success: true } f) { file = "script.txt"; text = f.Groups[1].Value; }
        if (Regex.Match(text, @"^[a-z0-9-]+/(script[.a-z]*|story\.json): (.+)$", RegexOptions.Singleline) is { Success: true } g) { file = g.Groups[1].Value; text = g.Groups[2].Value; }
        if (Regex.Match(text, @"^scene (.+?): (.+)$", RegexOptions.Singleline) is { Success: true } c) { scene = c.Groups[1].Value; text = c.Groups[2].Value; }
        if (Regex.Match(text, @"^line (\d+): (.+)$", RegexOptions.Singleline) is { Success: true } l) { line = int.Parse(l.Groups[1].Value, CultureInfo.InvariantCulture); text = l.Groups[2].Value; }
        if (Regex.Match(text, @"^s=(-?[\d.]+): (.+)$", RegexOptions.Singleline) is { Success: true } m) { s = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); text = m.Groups[2].Value; }
        else if (Regex.Match(text, @"\b(?:at|s=|turn|junction|footbridge) ?s?=?(\d+(?:\.\d+)?)") is { Success: true } a) s = float.Parse(a.Groups[1].Value, CultureInfo.InvariantCulture);
        string zh = Chinese(text) ?? text;
        if (scene != null) zh = $"場景 {scene}：{zh}";
        return new(scene != null ? $"scene {scene}: {text}" : text, zh, s, line, file);
    }

    public static string? Chinese(string text)
    {
        foreach (var (en, zh) in Table) if (en.Match(text) is { Success: true } m) return m.Result(zh);
        return null;
    }

    private static readonly (Regex En, string Zh)[] Table = [.. new (string, string)[]
    {
        // ---- a route
        (@"a route needs 2 to (\d+) stops, not (\d+)", "一條路線要有 2 至 $1 個站，現在是 $2 個"),
        (@"length (\d+) is over (\d+) m", "全長 $1 米，超過上限 $2 米"),
        (@"(.+) at (\S+) must be a multiple of 3, e\.g\. (\S+)", "$1 的位置 $2 必須是 3 的倍數，例如 $3"),
        (@"walledFrom (\d+) leaves no old town; use (\d+) or more", "圍城由 $1 開始，舊區就沒有地方；請用 $2 或以上"),
        (@"length (\d+) leaves no walled block; use (\d+) or more", "全長 $1 不夠放圍城；請用 $2 或以上"),
        (@"the first stop is the terminus: at (\S+), with shelter true", "第一個站是總站：位置 $1，要有候車亭"),
        (@"length (\d+) must run 100 m past the last stop, to (\d+)", "全長 $1：街道要在最後一站之後再走 100 米，即 $2"),
        (@"stop (\d+) needs a name and an english name", "第 $1 個站要有中文名和英文名"),
        (@"(.*): stops must be in order and 60 m apart", "$1：車站要順序排列，相隔 60 米或以上"),
        (@"(.*): too close to the terminus; use (\d+) or more", "$1：離總站太近，請用 $2 或以上"),
        (@"(.*): within 25 m of walledFrom, where the road narrows", "$1：離圍城入口不足 25 米，那裏路面收窄"),
        (@"(.*): an interchange has a shelter", "$1：轉車站要有候車亭"),
        (@"(.*): the pavement of the walled block is too narrow for a shelter", "$1：圍城的行人路太窄，放不下候車亭"),
        (@"footbridge at (\S+): too close to a side street", "行人天橋 $1：離橫街太近"),
        (@"(\w+) at (\S+): too close to a stop", "事件 $1（$2）：離車站太近"),
        (@"(\w+) at (\S+): too close to a side street", "事件 $1（$2）：離橫街太近"),
        (@"(.*): too close to a side street", "$1：離橫街太近"),
        (@"junction (\d+) needs a name and an english name", "第 $1 個路口要有中文名和英文名"),
        (@"(.*): a side street opens to the left, the right or both", "$1：橫街要開在左邊、右邊或兩邊"),
        (@"(.*): a turn needs traffic lights, left true and right true", "$1：轉彎的路口要有交通燈，左右都要開"),
        (@"(.*): traffic lights need a street on both sides", "$1：有交通燈的路口，兩邊都要有街"),
        (@"(.*): side streets lie in the old town, from (\d+) to (\d+)", "$1：橫街只能在舊區，由 $2 至 $3"),
        (@"(.*): turns must be 120 m apart, and left and right in turn, or the route would run into itself", "$1：轉彎要相隔 120 米，而且左右交替，否則路線會撞上自己"),
        (@"(.*): side streets must be in order and 72 m apart", "$1：橫街要順序排列，相隔 72 米或以上"),
        (@"(.*): a flyover needs traffic lights and a street straight on", "$1：天橋要架在有交通燈、而且直行的路口"),
        (@"footbridge at (\S+): they must be in order and 30 m apart", "行人天橋 $1：要順序排列，相隔 30 米或以上"),
        (@"footbridge at (\S+): its stairs need 18 m of houses on each side", "行人天橋 $1：樓梯兩邊各要有 18 米的樓房"),
        (@"footbridge at (\S+): they cross the old town or a trunk road", "行人天橋 $1：只能架在舊區或主幹道上"),
        (@"(\w+) at (\S+): must lie between (\d+) and the last stop", "事件 $1（$2）：要在 $3 和最後一站之間"),
        (@"(\w+) at (\S+): happenings must be in order, with 20 m between them", "事件 $1（$2）：要順序排列，中間隔 20 米"),
        // ---- a wide road
        (@"an expressway has 2 or 3 lanes each way, not (\d+)", "寬路每邊有 2 或 3 條車道，不能是 $1"),
        (@"expressway from (\d+) must be a multiple of 3", "寬路的起點 $1 必須是 3 的倍數"),
        (@"the expressway must end where the walled block begins, at (\d+), not (\d+)", "寬路要在圍城開始的地方結束，即 $1，不是 $2"),
        (@"expressway from (\d+): use (\d+) or more", "寬路的起點 $1：請用 $2 或以上"),
        (@"expressway from (\d+) to (\d+) is too short for its ramps; it needs (\d+) m", "寬路 $1 至 $2 太短，連斜路要 $3 米"),
        (@"the interchange and the tunnel must lie between the ramps", "轉車站和隧道要在兩段斜路之間"),
        (@"a tunnel is at least 60 m long", "隧道最短 60 米"),
        (@"the interchange must not lie in the tunnel", "轉車站不能在隧道裏"),
        (@"the interchange at (\S+) needs a stop there", "轉車站 $1 要有一個同一位置的車站"),
        (@"(.*): no stops on the expressway or within 30 m of it, except at its interchange", "$1：寬路上和它前後 30 米不能設站，轉車站除外"),
        (@"(.*): side streets must lie 45 m before the expressway", "$1：橫街要在寬路之前 45 米或以上"),
        (@"(\w+) at (\S+): not on the expressway", "事件 $1（$2）：不能在寬路上"),
        (@"the route comes back to the harbour", "路線繞回了海邊"),
        (@"s=(\d+) and s=(\d+): two streets in the same place", "$1 米和 $2 米：兩條街重疊了"),
        (@"two streets in the same place", "兩條街重疊了"),
        // ---- a finished street
        (@"grade (.+) over 10%", "坡度 $1，超過 10%"),
        (@"turn radius under 12 m", "轉彎半徑小於 12 米"),
        (@"(\w+) in the bus envelope \(x=(.+)\)", "$1 擋住了巴士（x=$2）"),
        (@"(.*): stop on a (.+) slope", "$1：車站在 $2 的斜坡上"),
        (@"(.*): stop too close to a junction", "$1：車站離路口太近"),
        (@"(.+) is wider than its building", "$1 比樓房還闊"),
        (@"(.*): pavement rises (.+) m into the shop", "$1：行人路高出店面 $2 米"),
        (@"(.*): (.+) m step at the door", "$1：門口有 $2 米高的梯級"),
        (@"(.*): a neighbour's wall crosses the room", "$1：鄰居的牆穿過店舖"),
        (@"(.*): ceiling cuts into the first floor", "$1：天花板插入了二樓"),
        (@"(.*): doorway blocked", "$1：門口被擋住"),
        (@"no (\w+) on this street", "這條街沒有 $1"),
        (@"(\d+) modelled shops is too many", "有內部的店舖太多：$1 間"),
        (@"(.*): no shop within a short walk", "$1：附近沒有店舖"),
        (@"turn (\d+): not a right angle", "轉彎 $1：不是直角"), (@"turn (\d+): not level", "轉彎 $1：不平"),
        (@"junction (\d+): road bends inside it", "路口 $1：路面在路口裏彎曲"), (@"junction (\d+): too steep", "路口 $1：太斜"),
        (@"(\w+) sign in bus envelope", "招牌（$1）擋住了巴士"), (@"(\w+) sign over road at (.+) m", "招牌（$1）在路面上空，只有 $2 米高"),
        (@"hanging sign cuts through a shopfront sign", "吊牌穿過了門面招牌"), (@"lamp in bus envelope", "街燈擋住了巴士"), (@"same sign repeated within 6 m", "6 米內有相同的招牌"),
        (@"footbridge (\d+): a wire runs through it", "行人天橋 $1：有電線穿過"),
        (@"plot (\d+): base floats (.+) m above the road", "樓房 $1：底部離地 $2 米"), (@"plot (\d+): ground floor buried (.+) m", "樓房 $1：地下埋了 $2 米"),
        (@"side (-?1): plots overlap at s=(.+)", "$1 邊：樓房在 $2 米重疊"), (@"side (-?1): hole in street wall at s=(.+)", "$1 邊：$2 米處的街牆有缺口"), (@"side (-?1): street wall stops at s=(.+)", "$1 邊：街牆在 $2 米就斷了"),
        // ---- a story
        (@"no title", "沒有標題"), (@"no free seat (.+)", "沒有空座位 $1"), (@"no preset (.+)", "沒有畫面風格 $1"), (@"rain goes from 0 to 1", "雨量由 0 至 1"),
        (@"at (\S+) is not between the first stop and the last", "起點 $1 不在第一站和最後一站之間"), (@"nobody called (\w+); there are (.+)", "沒有人物 $1；可用：$2"), (@"(\w+) stands off the street", "$1 站在街道之外"),
        (@"no (script[.a-z]*)", "沒有 $1"),
        (@"a choice has 1 to (\d+) Chinese characters, or (\d+) letters", "選項要有 1 至 $1 個中文字，或 $2 個字母"), (@"at most (\d+) choices", "最多 $1 個選項"),
        (@"a label needs a name: == name ==", "標記要有名稱：== 名稱 =="), (@"there are two labels called (.+)", "有兩個標記叫 $1"), (@"(.*) says nothing", "$1 沒有說話"),
        (@"(\d+) characters do not fit in the box; split it at (\d+) Chinese characters, or (\d+) letters", "$1 個字放不進對話框；每句最多 $2 個中文字或 $3 個字母，請分成兩句"),
        (@"@ needs a command", "@ 後面要有指令"), (@"write (@.+?)(, with spaces)?", "寫法：$1"), (@"there is no (@.+)", "沒有 $1 這個指令"),
        (@"(@\w+) takes one of the scenes in story\.json: (.*)", "$1 後面要是 story.json 裏的場景：$2"), (@"@title needs its text", "@title 後面要有文字"), (@"(@\w+) takes 0 to 1", "$1 由 0 至 1"),
        (@"@seat takes a free seat from assets/seats\.json, e\.g\. (\w+)", "@seat 後面要是空座位，例如 $1"), (@"@look degrees-right degrees-up \[seconds\]", "@look 向右幾度 向上幾度 [秒]"),
        (@"@vanish takes somebody of a scene's people who has ""loose"": true", "@vanish 只能用在設定為可以消失的人物"), (@"@have takes a thing and one of its pages: (.*)", "@have 後面是物品和它的一頁：$1"), (@"@lose takes a thing: (.*)", "@lose 後面是物品：$1"), (@"@end stands alone", "@end 後面不能有東西"),
        (@"(@(?:weather|camera|preset|bus|fade|wait|riders) .+)", "寫法：$1"),
        (@"no label == (.+) ==", "沒有標記 == $1 =="), (@"no stop (.+) on this scene's route", "這個場景的路線沒有車站 $1"), (@"no stop (.+)", "沒有車站 $1"), (@"the first thing in a script must be @scene", "劇本的第一行必須是 @scene"),
        (@"goes round and round without anything happening", "不停打轉，甚麼也沒有發生"), (@"still waiting after an hour(; the bus is on @bus hold)?", "等了一小時還沒有繼續（巴士可能被 @bus hold 停住了）"),
        (@"never reached in (\d+) plays: line (.+)", "試玩 $1 次都走不到：第 $2 行"), (@"nothing leads there", "沒有路可以走到這裏"),
        (@"(.+) is not in script\.txt", "$1 在 script.txt 裏沒有"), (@"(.+) from line (\d+) of script\.txt is missing at the end", "結尾缺少 script.txt 第 $2 行的 $1"), (@"(.+), where script\.txt has (.+) \(line (\d+)\)", "這裏是 $1，但 script.txt 第 $3 行是 $2"),
        // ---- the workbench itself
        (@"(.*): a name has 1 to 40 small letters, digits and hyphens", "$1：名稱只能用小寫英文字母、數字和連字號，最多 40 個"), (@"there is no asset (.+)", "沒有素材 $1"), (@"there is no story (.+)", "沒有故事 $1"), (@"there is a story (.+) already", "已經有故事 $1"),
        (@"(.+) has been changed outside the workbench; open the story again", "$1 在工作台以外被改過；請重新打開故事"), (@"a mark is fix or improve, with a priority from 1 to 3", "標記是待修改或待提升，優先次序由 1 至 3"),
    }.Select(x => (new Regex($"^(?:{x.Item1})$", RegexOptions.CultureInvariant | RegexOptions.Singleline), x.Item2))];
}
