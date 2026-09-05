"""bw_args - parse the arguments Blender hands the script after "--".

Blender's own argv (blender.exe --background --factory-startup file.blend --python x.py -- ...)
is stripped; only the tokens after the first "--" reach the parser. Any usage problem raises
UsageError, which the bw_log.run() contract maps to exit code 2 (never an argparse SystemExit,
so the BW_RESULT line is still printed).
"""

import argparse
import sys


class UsageError(Exception):
    """Argument/usage error -> exit 2."""


class _Parser(argparse.ArgumentParser):
    def error(self, message):  # argparse would sys.exit(2) here without a BW_RESULT line
        raise UsageError("%s: %s" % (self.prog, message))

    def exit(self, status=0, message=None):  # e.g. --help
        if message:
            sys.stderr.write(message)
        raise UsageError("help requested" if status == 0 else "exit %s" % status)


def script_argv(argv=None):
    """Tokens after the first '--' (empty list if there is none)."""
    argv = sys.argv if argv is None else argv
    if "--" in argv:
        return argv[argv.index("--") + 1:]
    return []


def make_parser(prog, description=""):
    return _Parser(prog=prog, description=description, add_help=True)


def parse(parser, argv=None):
    """Parse script argv; unknown options are usage errors. Returns argparse.Namespace."""
    args = script_argv(argv)
    ns, unknown = parser.parse_known_args(args)
    if unknown:
        raise UsageError("%s: unrecognized arguments: %s" % (parser.prog, " ".join(unknown)))
    return ns


def csv_list(value):
    """'a,b, c' -> ['a', 'b', 'c'] (empty tokens dropped)."""
    if value is None:
        return []
    return [t.strip() for t in str(value).split(",") if t.strip()]


def require_choice(value, choices, what):
    if value not in choices:
        raise UsageError("%s must be one of %s (got %r)" % (what, "|".join(choices), value))
    return value
