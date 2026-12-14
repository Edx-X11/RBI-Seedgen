package xyz.etworks.seedgen;

import java.io.IOException;
import java.io.PrintStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.time.format.DateTimeParseException;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

/** The seedgen command. */
public final class Main {
    public static final String VERSION = Main.class.getPackage().getImplementationVersion() != null
            ? Main.class.getPackage().getImplementationVersion() : "dev";

    static final String HELP = """
            RBI Seedgen %s: Minecraft seeds

              seedgen random [count]          random seeds (default 1)
              seedgen text <text...>          the seed Minecraft makes from what you'd type in the seed box
              seedgen phrase [count]          memorable phrases, with the seed each one gives
              seedgen today [--date YYYY-MM-DD]   the seed of the day (UTC date unless you give one)
              seedgen export <format> [count] [--out FILE]
                                              random seeds as txt, json, csv, properties or nbt
              seedgen --version | help

            Web version and daily seed API: https://seeds.etworks.xyz/
            """;

    public static void main(String[] args) {
        System.exit(run(args, System.out, System.err));
    }

    static int run(String[] args, PrintStream out, PrintStream err) {
        try {
            if (args.length == 0 || args[0].equals("help") || args[0].equals("--help") || args[0].equals("-h")) {
                out.print(HELP.formatted(VERSION));
                return 0;
            }
            switch (args[0]) {
                case "--version", "version" -> out.println("RBI Seedgen " + VERSION);
                case "random" -> Seeds.random(count(args, 1)).forEach(out::println);
                case "text" -> {
                    if (args.length < 2) { err.println("Give the text, like: seedgen text glacier"); return 2; }
                    String text = String.join(" ", Arrays.copyOfRange(args, 1, args.length));
                    Long seed = Seeds.fromText(text);
                    if (seed == null) { err.println("Empty text: Minecraft would pick a random seed."); return 2; }
                    out.println(seed);
                    out.println(Seeds.isNumeric(text) ? "(a number, so Minecraft uses it as it is)" : "(text, so Minecraft uses its hash: type it exactly, capitals and spaces count)");
                }
                case "phrase" -> {
                    for (int i = 0, n = count(args, 1); i < n; i++) {
                        String p = Seeds.phrase();
                        out.println(p + "\t" + Seeds.fromText(p));
                    }
                }
                case "today" -> {
                    LocalDate date = LocalDate.now(ZoneOffset.UTC);
                    int at = Arrays.asList(args).indexOf("--date");
                    if (at > 0) {
                        if (at + 1 >= args.length) { err.println("--date needs a date, like 2026-12-14"); return 2; }
                        date = LocalDate.parse(args[at + 1]);
                    }
                    out.println(Seeds.daily(date));
                }
                case "export" -> {
                    if (args.length < 2) { err.println("Give a format: txt, json, csv, properties or nbt"); return 2; }
                    Export.Format f = Export.Format.of(args[1]);
                    int n = args.length > 2 && !args[2].startsWith("--") ? Integer.parseInt(args[2]) : 10;
                    List<Export.Entry> entries = new ArrayList<>();
                    for (long s : Seeds.random(n)) entries.add(new Export.Entry(s, null));
                    byte[] bytes = Export.write(f, entries);
                    int at = Arrays.asList(args).indexOf("--out");
                    if (at > 0 && at + 1 < args.length) {
                        Files.write(Path.of(args[at + 1]), bytes);
                        out.println("Wrote " + n + " seeds to " + args[at + 1]);
                    } else if (f == Export.Format.NBT) {
                        err.println("NBT is binary: add --out seeds.nbt"); return 2;
                    } else out.write(bytes);
                }
                default -> { err.println("Unknown command " + args[0] + ". Try: seedgen help"); return 2; }
            }
            return 0;
        } catch (IllegalArgumentException | DateTimeParseException e) {
            err.println(e.getMessage());
            return 2;
        } catch (IOException e) {
            err.println("Couldn't write the file: " + e.getMessage());
            return 1;
        }
    }

    private static int count(String[] args, int fallback) {
        if (args.length < 2) return fallback;
        int n = Integer.parseInt(args[1]);
        if (n < 1 || n > 100_000) throw new IllegalArgumentException("Count must be 1 to 100000.");
        return n;
    }
}
