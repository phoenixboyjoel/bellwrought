"""bw_log - logging + the BW_RESULT line + exit-code contract for every Tools/blender script.

Contract (SHARED_CONTRACTS s11/s12 style, agreed with the PowerShell wrappers):
  * every script prints exactly one final line
        BW_RESULT {"ok":bool,"script":"...","errors":[...],"outputs":[...]}
  * exit codes: 0 pass, 1 validation failure, 2 usage error, 3 export/render failure
  * Blender must really exit non-zero: run() ends in sys.exit(code), which Blender propagates
    for --python scripts (verified in A2 B.1 and again by test (g) of the pipeline report).
"""

import datetime
import json
import os
import sys
import time
import traceback

EXIT_OK = 0
EXIT_VALIDATION = 1
EXIT_USAGE = 2
EXIT_FAILURE = 3


class ValidationFailure(Exception):
    """Raised by validators when the report lists failures -> exit 1."""

    def __init__(self, message, failures=None):
        super().__init__(message)
        self.failures = failures or []


class PipelineFailure(Exception):
    """Export/render/IO failure -> exit 3."""


def utc_now_iso():
    return datetime.datetime.now(datetime.timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z")


class Logger:
    """Line logger: stdout always, optional UTF-8 log file. Never raises on I/O."""

    def __init__(self, script, log_path=None):
        self.script = script
        self.log_path = log_path
        self.t0 = time.time()
        self._fh = None
        self.errors = []
        self.warnings = []
        self.outputs = []
        if log_path:
            try:
                d = os.path.dirname(os.path.abspath(log_path))
                if d:
                    os.makedirs(d, exist_ok=True)
                self._fh = open(log_path, "a", encoding="utf-8")
            except OSError as ex:
                print("[%s] WARN cannot open log file %s: %s" % (script, log_path, ex))
                self._fh = None
        self.info("start %s utc=%s" % (script, utc_now_iso()))

    def _emit(self, level, msg):
        line = "[%s] %-5s %s" % (self.script, level, msg)
        print(line, flush=True)
        if self._fh:
            try:
                self._fh.write(line + "\n")
                self._fh.flush()
            except OSError:
                pass

    def info(self, msg):
        self._emit("INFO", msg)

    def warn(self, msg):
        self.warnings.append(str(msg))
        self._emit("WARN", msg)

    def error(self, msg):
        self.errors.append(str(msg))
        self._emit("ERROR", msg)

    def output(self, path):
        """Register a produced file (absolute path) for the BW_RESULT outputs list."""
        p = os.path.abspath(path)
        if p not in self.outputs:
            self.outputs.append(p)
        self.info("output %s" % p)

    def asset_banner(self, family, subject, version, source=None):
        """Rule: every script logs asset family and version."""
        self.info("asset family=%s subject=%s version=%s source=%s" % (family, subject, version, source))

    def close(self):
        if self._fh:
            try:
                self._fh.close()
            except OSError:
                pass
            self._fh = None


def write_json(path, data):
    d = os.path.dirname(os.path.abspath(path))
    if d:
        os.makedirs(d, exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1, sort_keys=False, default=str)
        f.write("\n")
    os.replace(tmp, path)


def read_json(path):
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def bw_result(ok, script, errors, outputs, extra=None):
    payload = {"ok": bool(ok), "script": script, "errors": list(errors), "outputs": list(outputs)}
    if extra:
        payload.update(extra)
    line = "BW_RESULT " + json.dumps(payload, default=str)
    print(line, flush=True)
    return line


def run(script, main, log_path=None):
    """Execute main(log) under the exit-code contract and sys.exit with the code.

    main(log) returns None/0 on success or an int exit code; it may raise
    bw_args.UsageError (2), ValidationFailure (1), PipelineFailure (3). Any other exception is a
    pipeline failure (3) with the traceback in the log.
    """
    from . import bw_args

    log = Logger(script, log_path)
    code = EXIT_FAILURE
    extra = {}
    try:
        rc = main(log)
        code = EXIT_OK if rc in (None, 0) else int(rc)
    except bw_args.UsageError as ex:
        log.error("usage: %s" % ex)
        code = EXIT_USAGE
    except ValidationFailure as ex:
        for f in ex.failures:
            if str(f) not in log.errors:
                log.errors.append(str(f))
        if not ex.failures:
            log.error(str(ex))
        else:
            log._emit("ERROR", "%s (%d failure(s))" % (ex, len(ex.failures)))
        code = EXIT_VALIDATION
    except PipelineFailure as ex:
        log.error(str(ex))
        code = EXIT_FAILURE
    except Exception as ex:  # noqa: BLE001 - anything else is a pipeline failure, never a silent 0
        log.error("unhandled %s: %s" % (type(ex).__name__, ex))
        for line in traceback.format_exc().rstrip().splitlines():
            log._emit("TRACE", line)
        code = EXIT_FAILURE
    if code != EXIT_OK and not log.errors:
        log.errors.append("exit code %d without message" % code)
    extra["exitCode"] = code
    extra["seconds"] = round(time.time() - log.t0, 2)
    if log.warnings:
        extra["warnings"] = log.warnings
    log.info("end %s exit=%d seconds=%s" % (script, code, extra["seconds"]))
    log.close()
    bw_result(code == EXIT_OK, script, log.errors, log.outputs, extra)
    sys.stdout.flush()
    sys.stderr.flush()
    sys.exit(code)
