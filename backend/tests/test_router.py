import random

from visionapp.recipes import DecisionRules, Recipe, RoutingRules
from visionapp.router import after_claude, initial_status, route
from visionapp.schemas import ClaudeVerdict, FastLayerResult, InspectionStatus


def fast(result="OK", margin=0.9, defect=None, score=None, threshold=None):
    return FastLayerResult(result=result, margin=margin, defect_type=defect, score=score, threshold=threshold)


R = Recipe(product_code="X", routing=RoutingRules(margin_band=0.2, send_all_ng=True, sample_rate=0.0, always_send_defects=["Móp"]))


def test_near_threshold_is_sent():
    d = route(fast(margin=0.1), R, 0, 20)
    assert d.send and d.reason == "near_threshold"


def test_clear_ok_not_sent():
    d = route(fast(margin=0.9), R, 0, 20)
    assert not d.send and initial_status(fast(), d) == InspectionStatus.AUTO


def test_ng_and_defect_type():
    assert route(fast("NG", 0.9, "Xước"), R, 0, 20).reason == "ng"
    r2 = Recipe(product_code="X", routing=RoutingRules(always_send_defects=["Móp"]))
    assert route(fast("NG", 0.9, "Móp"), r2, 0, 20).reason == "defect_type"


def test_score_band():
    r = Recipe(product_code="X", routing=RoutingRules(score_band=0.05))
    assert route(fast(margin=None, score=0.72, threshold=0.7), r, 0, 20).reason == "near_score"


def test_random_sample():
    r = Recipe(product_code="X", routing=RoutingRules(sample_rate=1.0))
    assert route(fast(), r, 0, 20, random.Random(0)).reason == "random_sample"


def test_fast_error_goes_to_human_without_claude():
    d = route(fast("ERROR"), R, 0, 20)
    assert not d.send and initial_status(fast("ERROR"), d) == InspectionStatus.PENDING_HUMAN


def test_over_budget_keeps_only_uncertain_cases():
    assert route(fast(margin=0.1), R, 25, 20).send  # sát ngưỡng vẫn gửi
    d = route(fast("NG", 0.9), R, 25, 20)
    assert not d.send and d.reason == "budget_ng"
    assert route(fast(margin=0.1), R, 31, 20).reason == "budget_exceeded"  # quá 150%: dừng hẳn


def test_disabled_recipe():
    assert not route(fast(margin=0.0), Recipe(product_code="X", routing=RoutingRules(enabled=False)), 0, 20).send


def v(result, conf=0.9, agrees=True):
    return ClaudeVerdict(result=result, defects=[], confidence=conf, reason="r", agrees_with_fast_layer=agrees)


def test_after_claude_rules():
    r = Recipe(product_code="X", decision=DecisionRules(auto_accept_confidence=0.85, ng_requires_human=True))
    assert after_claude(fast("OK"), v("OK", 0.9), r) == (InspectionStatus.DECIDED, "OK")
    assert after_claude(fast("OK"), v("OK", 0.6), r)[0] == InspectionStatus.PENDING_HUMAN   # tin cậy thấp
    assert after_claude(fast("NG"), v("OK", 0.95, False), r)[0] == InspectionStatus.PENDING_HUMAN  # bất đồng
    assert after_claude(fast("NG"), v("NG", 0.99), r)[0] == InspectionStatus.PENDING_HUMAN  # NG cần người
    assert after_claude(fast("OK"), v("UNSURE", 0.5), r)[0] == InspectionStatus.PENDING_HUMAN
    assert after_claude(fast("OK"), None, r)[0] == InspectionStatus.PENDING_HUMAN
    r2 = Recipe(product_code="X", decision=DecisionRules(ng_requires_human=False))
    assert after_claude(fast("NG"), v("NG", 0.99), r2) == (InspectionStatus.DECIDED, "NG")
