using System.Net;

namespace Espalier;

/// <summary>A change that repair made in the platform, put up for review from the page. The host is a repository in a folder, and its tool is scripted.</summary>
static partial class SelfCheck
{
    static void ChangePutUp(string tmp, string espalier, Action<bool, string> Check)
    {
        var machine = new Machine(espalier);
        if (App.Git(machine, tmp, "--version") == null) return;
        string home = Path.Combine(tmp, "put-up"), lib = Path.Combine(tmp, "put-up-lib"), host = Path.Combine(tmp, "put-up-host.git");
        T.WriteText(Path.Combine(lib, "Door.cs"), "// a door\n");
        string? Git(params string[] args) => App.Git(machine, lib, args)?.Trim();
        string? Host(params string[] args) => App.Git(machine, host, args)?.Trim();
        void Commit(string text, params string[] message)
        {
            T.WriteText(Path.Combine(lib, "Door.cs"), text);
            Git("add", "Door.cs");
            Git(new[] { "commit", "-q" }.Concat(message.SelectMany(m => new[] { "-m", m })).ToArray());
        }
        Git("init", "-q");
        Git("symbolic-ref", "HEAD", "refs/heads/master");
        foreach (var (key, value) in new[] { ("user.email", "selfcheck@example.invalid"), ("user.name", "Espalier self-check"), ("core.hooksPath", "no-hooks") }) Git("config", key, value);
        Commit("// a door\n", "A door");
        App.Git(machine, tmp, "init", "-q", "--bare", host);
        Git("remote", "add", "origin", host);
        Git("push", "-q", "origin", "master");
        Git("checkout", "-q", "-b", "fix/door-turns");
        Commit("// a door that turns\n", "Doors: a door turns", "It was nailed <shut>.\n\n- Callers: none changes.", "Co-Authored-By: A Model <model@example.invalid>");
        Git("checkout", "-q", "-b", "fix/door-closes", "master");
        Commit("// a door that closes\n", "Doors: a door closes", "It stood open.");
        Commit("// a door that closes softly\n", "Doors: it closes softly");
        Git("checkout", "-q", "master");

        T.Write(Path.Combine(tmp, "put-up-pack", "pack.md"), new[] { "PACK: put-up-pack", $"PLATFORM: {lib}", "RULES: NONE", "BUILD: NONE", "BUILD OUTPUT: bin" });
        void W(string file, params string[] lines) => T.Write(Path.Combine(home, App.StateFolder, file), lines);
        W("app.md", "APP: put up", "PACK: ../put-up-pack", "CODE: code");
        W("description.md", "A house with doors.");
        W("roles.md", "owner: Tester", "platform-maintainer: Tester", "repair: s-opus", "hold: repair", "ask: shape");
        void Asked(string id, string state, string change) =>
            W($"requests/{id}.md", new[] { $"REQUEST: {id}", "KIND: defect", "WHAT: The house of put up needs its doors mended.", "WHERE: Door.cs", "WAITING: NONE", $"STATE: {state}" }
                .Concat(change.Length > 0 ? new[] { $"CHANGE: {change}" } : Array.Empty<string>()).Concat(new[] { "", "- Door.cs:1, the door." }).ToArray());
        // The line is as models have written it: with what to type, the default branch before the one it is on, and marks around names.
        Asked("R0001", "sent", "one commit on top of master, on the branch `fix/door-turns`, in the platform's folder. Not pushed. To put it up: git push -u origin fix/door-turns, then gh pr create --base master");
        Asked("R0002", "sent", "branch fix/door-closes, not pushed");
        Asked("R0003", "sent", "branch fix/was-removed, not pushed");
        Asked("R0004", "sent", "branch fix/door-turns, up for review at https://host.example/lib/pull/3.");
        Asked("R0005", "open", "");

        var tool = Repository.Tool;
        var calls = new List<string[]>();
        Func<string[], (int Code, string Out, string Err)?> answers = _ => null;
        Repository.Tool = (_, _, args) => { calls.Add(args); return answers(args); };
        try
        {
            var runs = new PageRuns();
            string Get(string id) => Ask.Respond(new App(espalier, home), "GET", "/" + id, "", "tok", runs).Content;
            (string Status, string Type, string Content, string? Location) Press(string id, string title, string text) =>
                Ask.Respond(new App(espalier, home), "POST", "/offer", $"token=tok&id={id}&title={WebUtility.UrlEncode(title)}&text={WebUtility.UrlEncode(text)}", "tok", runs);
            string? On(string branch) => Host("rev-parse", "--verify", "--quiet", $"refs/heads/{branch}");
            string? PullOf(string id) => T.Get(T.Read(Path.Combine(home, App.StateFolder, "requests", id + ".md")), Repository.RequestOn);
            string Given(string[] args, string name) => args.SkipWhile(x => x != name).Skip(1).FirstOrDefault() ?? "";
            // How many requests the list beside it says are in a pull request. R0004 is from the start.
            int InOne(string page) => page.Split("a change waits in a pull request").Length - 1;
            const string button = "<button>Open a pull request</button>", pull = "https://host.example/lib/pull/1", pull2 = "https://host.example/lib/pull/2";

            // 116. The button is on a request whose change is on a branch of the platform, with what the commits there say.
            string first = Get("R0001"), two = Get("R0002");
            Check(first.Contains(button) && first.Contains("<code>fix/door-turns</code>") && first.Contains("value=\"Doors: a door turns\"") && first.Contains("It was nailed &lt;shut&gt;.") && first.Contains("- Callers: none changes.</textarea>")
                  && !first.Contains("Co-Authored-By") && two.Contains("value=\"Doors: a door closes\"") && two.Contains("**Doors: it closes softly**</textarea>") && two.Contains("It stood open.")
                  && !Get("R0003").Contains(button) && !Get("R0005").Contains(button) && Get("R0004") is var named && !named.Contains(button) && named.Contains("<a href=\"https://host.example/lib/pull/3\"")
                  && calls.Count == 0,
                "a request whose change repair left on a branch of the platform has a button for a pull request, with what the commits on that branch say, and the host is not asked to draw it; " +
                "one that is open, whose branch is gone, or that is in a pull request already has none");

            // 117. Nothing is sent where the host's tool is missing or signed out. Pressed, the branch is sent and what the person wrote is the pull request.
            var missing = Press("R0001", "", "My own words.");
            answers = _ => (4, "", "To get started with GitHub CLI, please run: gh auth login");
            var signedOut = Press("R0001", "", "");
            bool unsent = missing.Content.Contains("gh, was not found") && missing.Content.Contains("<pre>My own words.</pre>") && signedOut.Content.Contains("please run: gh auth login") && On("fix/door-turns") == null && PullOf("R0001") == null;
            calls.Clear();
            answers = args => args[1] switch { "list" => (0, "[]", ""), "create" => (0, $"Creating pull request\n{pull}\n", ""), _ => (1, "", "not expected") };
            var pressed = Press("R0001", "A door that turns", "First.\r\n\r\nSecond.");
            string[] made = calls.LastOrDefault() ?? Array.Empty<string>();
            string after = Get("R0001");
            bool opened = pressed.Status.StartsWith("303") && pressed.Location == "/R0001?done=R0001.told" && calls.Select(c => c[1]).SequenceEqual(new[] { "list", "create" }) && Given(made, "--head") == "fix/door-turns"
                          && Given(made, "--title") == "A door that turns" && Given(made, "--body") == "First.\n\nSecond." && On("fix/door-turns") == Git("rev-parse", "fix/door-turns") && On("master") == Git("rev-parse", "master")
                          && PullOf("R0001") == pull && after.Contains($"<a href=\"{pull}\"") && !after.Contains(button) && after.Contains("It is merged</button>") && InOne(first) == 1 && InOne(after) == 2
                          && T.Read(Path.Combine(home, App.StateFolder, "ledger.md")).Count(l => l.Contains($"| R0001 |") && l.Contains($"opened a pull request for its change: {pull}")) == 1;
            Check(unsent && opened && Press("R0001", "", "").Content.Contains("is in a pull request already") && Press("R0005", "", "").Content.Contains("it is open"),
                "nothing is sent where the host's tool is missing or signed out, and what the person wrote is given back; pressed, that branch alone is sent, the pull request says what the person wrote, " +
                "the request names it, and nothing is merged");

            // 118. One that is open for the branch is found and not opened twice. From the console it says what the commits say.
            calls.Clear();
            answers = args => args[1] == "list" ? (0, $"[{{\"url\":\"{pull2}\"}}]", "") : (1, "", "not expected");
            string found = Repository.PutUp(new App(espalier, home), "r0002", null, null, "Tester");
            bool kept = found.Contains("was open for it already") && PullOf("R0002") == pull2 && calls.Count == 1 && On("fix/door-closes") == Git("rev-parse", "fix/door-closes");
            T.Write(Path.Combine(home, App.StateFolder, "requests", "R0002.md"), T.Read(Path.Combine(home, App.StateFolder, "requests", "R0002.md")).Where(l => !l.StartsWith(Repository.RequestOn)));
            answers = args => args[1] == "list" ? (0, "", "") : (0, pull2, "");
            Repository.PutUp(new App(espalier, home), "R0002", null, null, "Tester");
            Check(kept && Given(calls[^1], "--title") == "Doors: a door closes" && Given(calls[^1], "--body") == "**Doors: a door closes**\n\nIt stood open.\n\n**Doors: it closes softly**",
                "a pull request that is open for the branch already is written on the request, and no second one is opened; from the console it says what the commits say");
        }
        finally { Repository.Tool = tool; }
    }
}
