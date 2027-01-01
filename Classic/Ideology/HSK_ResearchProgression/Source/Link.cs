using System;
using System.Linq;
using System.Xml;
using Verse;

namespace HSK.ResearchProgression;

// Для списков прямых ссылок. Состояние проверяется полностью до первой записи.
public sealed class Link : PatchOperation
{
    public string package, type, target, field, expected, remove, add, reason;

    protected override bool ApplyWorker(XmlDocument xml)
    {
        if (ApplyTo(xml, ModsConfig.IsActive, out string error)) return true;
        Log.Error($"[HSK Research] {package} {type}/{target}/{field} — {error}. {reason}");
        return false;
    }

    public bool ApplyTo(XmlDocument xml, Func<string, bool> active, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(package) || string.IsNullOrWhiteSpace(reason))
            return Fail("Нет пакета или обоснования", out error);
        if (!active(package)) return true;
        string relation = field switch {
            "prerequisites" or "hiddenPrerequisites" when type == "ResearchProjectDef" => "ResearchProjectDef",
            "researchPrerequisites" when type is "ThingDef" or "RecipeDef" => "ResearchProjectDef",
            "recipeUsers" when type == "RecipeDef" => "ThingDef",
            _ => null
        };
        if (relation == null || string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(add)
            || string.IsNullOrWhiteSpace(expected) || add == remove)
            return Fail("Неполное или неизвестное правило", out error);

        XmlElement Find(string kind, string id)
        {
            var matches = xml.DocumentElement.ChildNodes.OfType<XmlElement>()
                .Where(e => e.Name == kind && e["defName"]?.InnerText == id).Take(2).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }
        var owner = Find(type, target);
        if (owner == null || Find(relation, add) == null || (type == relation && target == add))
            return Fail("Нет однозначной цели или новой ссылки " + add, out error);
        var lists = owner.ChildNodes.OfType<XmlElement>().Where(x => x.Name == field).ToList();
        if (lists.Count != 1) return Fail("Ожидался один список", out error);
        var list = lists[0];
        var entries = list.ChildNodes.OfType<XmlElement>().ToList();
        if (entries.Any(e => e.Name != "li" || e.ChildNodes.OfType<XmlElement>().Any()))
            return Fail("Неизвестный формат списка", out error);
        if (entries.Any(e => e.InnerText == add && e.HasAttributes))
            return Fail("Новая связь уже существует с отдельным условием", out error);
        var old = entries.Where(e => e.InnerText == remove).ToList();
        int count = entries.Count(e => e.InnerText == add);
        if (count > 1 || old.Count > 1) return Fail("Ссылка повторяется", out error);
        foreach (var id in expected.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (!(id == remove && count == 1) && entries.Count(e => e.InnerText == id) != 1)
                return Fail("Нарушено ожидаемое условие " + id, out error);
        if (count == 1 && old.Count == 0) return true;
        if (remove != null)
        {
            if (old.Count != 1 || old[0].HasAttributes || count != 0)
                return Fail("Неожиданная заменяемая связь " + remove, out error);
            old[0].InnerText = add;
        }
        else list.AppendChild(xml.CreateElement("li")).InnerText = add;
        return true;
    }

    private static bool Fail(string message, out string error) { error = message; return false; }
}
