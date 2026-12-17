"""Independent Python validator for NavLink v1 messages (docs/20 sections 8-9).

Second implementation of the same rules as the C# core; the test suite checks
both agree on the shared example corpus, and the simulator validates every body
it produces.
"""
import json
import re

MAX_BODY = 1024
MAX_DEPTH = 4
MAX_MEMBERS = 32
SID_RE = re.compile(r"^[0-9a-f]{8}$")
ERROR_CODES = {"VERSION", "SESSION", "BADREQ", "BUSY", "INTERNAL"}


class Invalid(Exception):
    def __init__(self, code, detail=""):
        super().__init__(f"{code}: {detail}")
        self.code = code


def _no_dupes(pairs):
    seen = set()
    for k, _ in pairs:
        if k in seen:
            raise Invalid("DuplicateKey", k)
        seen.add(k)
    return dict(pairs)


def _reject_constant(name):
    raise Invalid("BadJson", name)


def _depth(v, d=1):
    if isinstance(v, dict):
        if d > MAX_DEPTH:
            raise Invalid("TooDeep")
        if len(v) > MAX_MEMBERS:
            raise Invalid("TooManyMembers")
        for x in v.values():
            _depth(x, d + 1)
    elif isinstance(v, list):
        if d > MAX_DEPTH:
            raise Invalid("TooDeep")
        if len(v) > MAX_MEMBERS:
            raise Invalid("TooManyMembers")
        for x in v:
            _depth(x, d + 1)


def _code_points(s):
    n = 0
    for ch in s:
        o = ord(ch)
        if o < 0x20 or 0x7F <= o <= 0x9F or 0xD800 <= o <= 0xDFFF:
            return -1
        n += 1
    return n


def parse(body: bytes):
    """Validate one message body; returns the decoded dict or raises Invalid."""
    if not body:
        raise Invalid("Empty")
    if len(body) > MAX_BODY:
        raise Invalid("TooLarge", str(len(body)))
    if body[:3] == b"\xef\xbb\xbf":
        body = body[3:]
    try:
        text = body.decode("utf-8", errors="strict")
    except UnicodeDecodeError:
        raise Invalid("BadUtf8")
    # json.loads rejects leading zeros itself; NaN/Infinity are rejected via parse_constant.
    try:
        v = json.loads(text, object_pairs_hook=_no_dupes, parse_constant=_reject_constant,
                       parse_float=lambda s: ("__float__", s), strict=True)
    except Invalid:
        raise
    except (ValueError, RecursionError) as e:
        raise Invalid("BadJson", str(e))
    if not isinstance(v, dict):
        raise Invalid("NotObject")
    _depth(v)
    t = _req_str(v, "t", 16)
    if t == "hello":
        _int(v, "v", 1, 255, True)
        _sid(v)
        _int(v, "poll", 250, 10000, False)
        _str(v, "srv", 32, False)
    elif t == "state":
        _int(v, "v", 1, 255, True)
        _sid(v)
        _int(v, "seq", 1, 2**31 - 1, True)
        _int(v, "age", 0, 3600000, True)
        st = _int(v, "st", 0, 4, True)
        g = st == 1
        _int(v, "man", 0, 255, g)
        _int(v, "dist", 0, 1000000, g)
        _int(v, "rd", 0, 5000000, g)
        _int(v, "rt", 0, 360000, g)
        _int(v, "eta", 0, 14399, g)
        _str(v, "road", 64, False)
        _str(v, "cur", 64, False)
        _int(v, "spd", 0, 300, False)
        _int(v, "lim", 0, 300, False)
        _int(v, "dn", 0, 2, False)
    elif t == "err":
        code = _req_str(v, "code", 16)
        if code not in ERROR_CODES:
            raise Invalid("OutOfRange", code)
        _str(v, "msg", 128, False)
        _int(v, "min", 1, 255, False)
        _int(v, "max", 1, 255, False)
        _int(v, "retry", 0, 60000, False)
    else:
        raise Invalid("UnknownType", t)
    return v


def _req_str(v, k, n):
    if k not in v:
        raise Invalid("MissingField", k)
    return _str(v, k, n, True)


def _str(v, k, n, req):
    if k not in v:
        if req:
            raise Invalid("MissingField", k)
        return None
    s = v[k]
    if not isinstance(s, str):
        raise Invalid("WrongType", k)
    c = _code_points(s)
    if c < 0 or c > n:
        raise Invalid("BadString", k)
    return s


def _sid(v):
    s = _req_str(v, "sid", 16)
    if not SID_RE.match(s):
        raise Invalid("BadSid", s)


def _int(v, k, lo, hi, req):
    if k not in v:
        if req:
            raise Invalid("MissingField", k)
        return None
    x = v[k]
    if isinstance(x, bool) or not isinstance(x, int):
        raise Invalid("WrongType", k)
    if x < lo or x > hi:
        raise Invalid("OutOfRange", k)
    return x
