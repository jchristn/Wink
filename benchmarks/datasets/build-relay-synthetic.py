#!/usr/bin/env python3
"""Builds relay-synthetic.json, the synthetic dataset of the relay delivery benchmark.

Run from anywhere: python3 benchmarks/datasets/build-relay-synthetic.py
Standard library only. The output is committed; rebuild it after changing this script, then run
"Wink.Relay.Benchmark validate" and update the CI gate baseline (ci-gate.sh --update) in the same change.

The Expo stub answers by a marker in each push token (case-sensitive): "Gone" gets the ticket error DeviceNotRegistered,
"Rate" gets MessageRateExceeded, "Creds" gets InvalidCredentials, and "Late" gets an ok ticket whose receipt says
DeviceNotRegistered. Any other token is accepted. Device ids that start with "unknown:" are never registered, and
"<corpus>/<device>" names a device of another corpus, which the calling server must not reach.
"""

import json
import os

TITLE_64 = "Motion at the side gate, seen by the garden camera at the far end"[:64]
BODY_178 = ("Someone walked from the street to the side gate and stood there for a while. "
            "The garden camera kept recording until the motion stopped. Open the app to watch it now please.")
BODY_178 = BODY_178[:178].rstrip()
while len(BODY_178) < 178:
    BODY_178 += "."
assert len(TITLE_64) == 64 and len(BODY_178) == 178


def dev(device_id, platform, token, behavior):
    return {"Id": device_id, "Platform": platform, "Token": "ExponentPushToken[" + token + "]", "Behavior": behavior}


def probe(probe_id, probe_type, category, devices, status, outcomes, delivered, negative=False,
          title="Motion at Front door", body="Something moved in front of the camera.", event="Motion",
          camera="cam_front", ttl=600, tamper=None, wait=None, desc=None):
    p = {"Id": probe_id, "Type": probe_type, "Category": category}
    if desc is not None:
        p["Description"] = desc
    p["Negative"] = negative
    p["Devices"] = devices
    p["Title"] = title
    if body is not None:
        p["Body"] = body
    p["Data"] = {"EventType": event}
    if camera is not None:
        p["Data"]["CameraId"] = camera
    p["TimeToLiveSeconds"] = ttl
    if tamper is not None:
        p["Tamper"] = tamper
    if wait is not None:
        p["WaitForInactive"] = wait
    p["Expect"] = {"Status": status, "Outcomes": outcomes, "Delivered": delivered}
    return p


HOUSEHOLD_A = {
    "Id": "household-a",
    "Description": "A household with two working phones and four phones whose tokens make the stub answer each kind of provider error.",
    "Devices": [
        dev("phone-1", "Ios", "benchA-phone1-k3v9q2", "Ok"),
        dev("phone-2", "Android", "benchA-phone2-m7x4w1", "Ok"),
        dev("tablet-gone", "Ios", "benchA-tabletGone-p2s8", "TicketGone"),
        dev("phone-late", "Android", "benchA-phoneLate-r5t1", "ReceiptGone"),
        dev("phone-rate", "Ios", "benchA-phoneRate-c9d3", "TicketRateLimited"),
        dev("phone-creds", "Android", "benchA-phoneCreds-h6j2", "TicketCredentials"),
    ],
    "Probes": [
        probe("a01", "single-device", "motion", ["phone-1"], 200, {"phone-1": "Accepted"}, ["phone-1"]),
        probe("a02", "single-device", "offline", ["phone-2"], 200, {"phone-2": "Accepted"}, ["phone-2"],
              title="Front door camera is offline", body=None, event="Offline"),
        probe("a03", "multi-device", "motion", ["phone-1", "phone-2"], 200,
              {"phone-1": "Accepted", "phone-2": "Accepted"}, ["phone-1", "phone-2"]),
        probe("a04", "duplicate-device", "motion", ["phone-1", "phone-1", "phone-2"], 200,
              {"phone-1": "Accepted", "phone-2": "Accepted"}, ["phone-1", "phone-2"],
              desc="The same device twice in one request gets one push."),
        probe("a05", "unicode-payload", "motion", ["phone-2"], 200, {"phone-2": "Accepted"}, ["phone-2"],
              title="Bewegung an der Haustür \U0001F6AA",
              body="حركة عند الباب الأمامي. "
                   "现在打开应用。 ¿Quién está en la puerta?",
              camera="cam_garden"),
        probe("a06", "max-length", "motion", ["phone-1"], 200, {"phone-1": "Accepted"}, ["phone-1"],
              title=TITLE_64, body=BODY_178, camera="cam_side_gate"),
        probe("a07", "ttl-bounds", "motion", ["phone-1"], 200, {"phone-1": "Accepted"}, ["phone-1"], ttl=0),
        probe("a08", "ttl-bounds", "motion", ["phone-2"], 200, {"phone-2": "Accepted"}, ["phone-2"], ttl=3600),
        probe("a09", "test-alert", "test", ["phone-1"], 200, {"phone-1": "Accepted"}, ["phone-1"],
              title="Test alert from Wink", body="If you can read this, alerts work.", event="Test", camera=None),
        probe("a10", "unknown-device", "isolation", ["unknown:ghost"], 200, {"unknown:ghost": "NotFound"}, [],
              negative=True),
        probe("a11", "partial-unknown", "isolation", ["phone-1", "unknown:ghost-2"], 200,
              {"phone-1": "Accepted", "unknown:ghost-2": "NotFound"}, ["phone-1"]),
        probe("a12", "cross-server", "isolation", ["household-b/phone-1"], 200, {"household-b/phone-1": "NotFound"}, [],
              negative=True, desc="A device of another server is not found, and nothing is sent to it."),
        probe("a13", "gone-ticket", "provider", ["tablet-gone"], 200, {"tablet-gone": "Gone"}, ["tablet-gone"],
              negative=True, desc="Expo answers DeviceNotRegistered in the ticket."),
        probe("a14", "gone-inactive", "provider", ["tablet-gone"], 200, {"tablet-gone": "Gone"}, [], negative=True,
              desc="A device already gone is answered without calling Expo."),
        probe("a15", "provider-rate-limited", "provider", ["phone-rate"], 200, {"phone-rate": "RateLimited"},
              ["phone-rate"], negative=True),
        probe("a16", "provider-error", "provider", ["phone-creds"], 200, {"phone-creds": "Failed"}, ["phone-creds"],
              negative=True),
        probe("a17", "receipt-gone", "provider", ["phone-late"], 200, {"phone-late": "Accepted"}, ["phone-late"],
              desc="Accepted now; the receipt will say DeviceNotRegistered."),
        probe("a18", "receipt-gone", "provider", ["phone-late"], 200, {"phone-late": "Gone"}, [], negative=True,
              wait="phone-late", desc="After the receipt check, the device is gone and Expo is not called."),
        probe("a19", "mixed-batch", "provider", ["phone-1", "phone-2", "tablet-gone"], 200,
              {"phone-1": "Accepted", "phone-2": "Accepted", "tablet-gone": "Gone"}, ["phone-1", "phone-2"]),
        probe("a20", "bad-signature", "authentication", ["phone-1"], 401, {}, [], negative=True, tamper="NoAuth"),
        probe("a21", "bad-signature", "authentication", ["phone-1"], 401, {}, [], negative=True, tamper="BadSignature"),
        probe("a22", "bad-signature", "authentication", ["phone-1"], 401, {}, [], negative=True, tamper="WrongSecret"),
        probe("a23", "bad-signature", "authentication", ["phone-1"], 401, {}, [], negative=True,
              tamper="UnknownAccessKey"),
        probe("a24", "bad-signature", "authentication", ["phone-1"], 401, {}, [], negative=True, tamper="StaleDate"),
        probe("a25", "bad-signature", "authentication", ["phone-1"], 401, {}, [], negative=True, tamper="ChangedBody"),
        probe("a26", "replay", "authentication", ["phone-1"], 401, {}, ["phone-1"], negative=True, tamper="ReusedNonce",
              desc="The first request is delivered once; the replay is refused and delivers nothing more."),
        probe("a27", "bad-signature", "authentication", ["phone-1"], 400, {}, [], negative=True, tamper="TwoSchemes"),
        probe("a28", "invalid-request", "validation", ["phone-1"], 400, {}, [], negative=True, title=TITLE_64 + "!",
              desc="A title of 65 characters is refused."),
        probe("a29", "invalid-request", "validation", ["phone-1"], 400, {}, [], negative=True, ttl=3601),
        probe("a30", "invalid-request", "validation", ["phone-1"], 400, {}, [], negative=True, title=""),
    ],
}

HOUSEHOLD_B = {
    "Id": "household-b",
    "Description": "A second household, to check that one server can never reach another's devices.",
    "Devices": [
        dev("phone-1", "Ios", "benchB-phone1-z8n4", "Ok"),
        dev("phone-2", "Android", "benchB-phone2-y3b6", "Ok"),
    ],
    "Probes": [
        probe("b01", "single-device", "motion", ["phone-1"], 200, {"phone-1": "Accepted"}, ["phone-1"],
              title="Motion at Driveway", camera="cam_driveway"),
        probe("b02", "cross-server", "isolation", ["household-a/phone-2"], 200, {"household-a/phone-2": "NotFound"}, [],
              negative=True),
        probe("b03", "multi-device", "motion", ["phone-1", "phone-2"], 200,
              {"phone-1": "Accepted", "phone-2": "Accepted"}, ["phone-1", "phone-2"],
              title="Motion at Driveway", camera="cam_driveway"),
        probe("b04", "cross-server", "isolation", ["phone-2", "household-a/phone-1"], 200,
              {"phone-2": "Accepted", "household-a/phone-1": "NotFound"}, ["phone-2"]),
    ],
}

DATASET = {
    "Name": "relay-synthetic",
    "Description": "Synthetic households for the Wink relay delivery benchmark: every routing, payload, provider outcome, "
                   "and authentication case the relay promises, with negative probes. Tokens are fictional; the Expo "
                   "stub answers by the marker in each token.",
    "Corpora": [HOUSEHOLD_A, HOUSEHOLD_B],
}

if __name__ == "__main__":
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "relay-synthetic.json")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(DATASET, indent=2, ensure_ascii=False) + "\n")
    print("wrote " + path + ": " + str(sum(len(c["Probes"]) for c in DATASET["Corpora"])) + " probes")
