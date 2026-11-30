import { describe, expect, it } from "vitest";
import { messageModules, messages, type MessageEntry } from "../messages";
import { dateLocale } from "../dates";
import { fill, translator } from "../translate";

// 2026-11-22-5485a: the dictionary is complete in both languages — every key has English and German, a plural has both
// forms in both, and the German text names the same placeholders as the English one, so no value is dropped.

function placeholders(text: string): string[] {
  return [...text.matchAll(/\{(\w+)\}/g)].map((match) => match[1]).sort();
}

function texts(entry: MessageEntry, language: "en" | "de"): string[] {
  const form = entry[language];
  return typeof form === "string" ? [form] : [form.one, form.other];
}

describe("messages", () => {
  const entries = Object.entries(messages) as [string, MessageEntry][];

  it("Messages_EveryKey_HasEnglishAndGermanText", () => {
    const empty = entries.filter(([, entry]) => [...texts(entry, "en"), ...texts(entry, "de")].some((text) => text.trim() === ""));
    expect(empty.map(([key]) => key)).toEqual([]);
  });

  it("Messages_EveryKey_NamesTheSamePlaceholdersInBothLanguages", () => {
    const differ = entries.filter(([, entry]) => {
      const [en, de] = [texts(entry, "en"), texts(entry, "de")];
      return en.some((text, at) => placeholders(text).join() !== placeholders(de[at]).join());
    });
    expect(differ.map(([key]) => key)).toEqual([]);
  });

  // 2026-11-30-de1ee: the product is codeably in both languages; no text names it by its old name.
  it("Messages_NoText_NamesTheOldProductName", () => {
    const old = entries.filter(([, entry]) =>
      [...texts(entry, "en"), ...texts(entry, "de")].some((text) => /agent[ -]smith/i.test(text)));
    expect(old.map(([key]) => key)).toEqual([]);
  });

  it("Messages_APluralEntry_IsPluralInBothLanguages", () => {
    const mixed = entries.filter(([, entry]) => (typeof entry.en === "string") !== (typeof entry.de === "string"));
    expect(mixed).toEqual([]);
  });

  it("Messages_AKeyTwoModulesDefine_IsReported", () => {
    // 2026-11-23-5669a: the spread keeps the later module's text silently, so a shared key is caught here.
    const owner = new Map<string, string>();
    const shared: string[] = [];
    for (const [name, module] of Object.entries(messageModules)) {
      for (const key of Object.keys(module)) {
        if (owner.has(key)) shared.push(`${key} (${owner.get(key)}, ${name})`);
        else owner.set(key, name);
      }
    }
    expect(shared).toEqual([]);
  });

  it("DateLocale_FollowsTheChosenLanguage", () => {
    expect(dateLocale("de")).toBe("de-DE");
    expect(dateLocale("en")).toBe("en-GB");
  });

  it("Messages_AKeyWithoutGerman_DoesNotCompile", () => {
    // @ts-expect-error a key with no German text is not an entry
    const missing: MessageEntry = { en: "Keep chatting" };
    expect(missing).toBeDefined();
  });
});

describe("translator", () => {
  it("Translator_German_ReadsTheGermanText", () => {
    expect(translator("de")("dialog.decision.keepChatting")).toBe("Weiter chatten");
    expect(translator("en")("dialog.decision.keepChatting")).toBe("Keep chatting");
  });

  it("Translator_APlural_PicksOneOrOtherByCount", () => {
    const de = translator("de");
    expect(de("dialog.approval.createTickets", { count: 1 })).toBe("1 Ticket anlegen");
    expect(de("dialog.approval.createTickets", { count: 3 })).toBe("3 Tickets anlegen");
    expect(de("dialog.approval.createTickets", { count: 0 })).toBe("0 Tickets anlegen");
  });

  it("Translator_Placeholders_AreFilledFromTheParams", () => {
    expect(translator("en")("dialog.ticket.on", { tracker: "jira" })).toBe("on jira");
  });

  it("Fill_AMissingParam_LeavesThePlaceholderAsWritten_AndAValueIsNotReadAgain", () => {
    expect(fill("{a} and {b}", { a: "{b}" })).toBe("{b} and {b}");
  });

  it("Translator_SameLanguage_IsTheSameFunction", () => {
    expect(translator("de")).toBe(translator("de"));
  });
});
