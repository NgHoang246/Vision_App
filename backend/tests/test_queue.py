import fakeredis
import pytest

from visionapp.db import Database
from visionapp.queue import RedisStreamQueue, SqlQueue


@pytest.fixture(params=["sql", "redis"])
def queue(request, tmp_path):
    if request.param == "sql":
        db = Database(f"sqlite:///{(tmp_path / 'q.db').as_posix()}")
        db.create_all()
        return SqlQueue(db, lease_s=0)
    return RedisStreamQueue(fakeredis.FakeRedis(decode_responses=True), lease_s=0)


def test_publish_consume_ack(queue):
    queue.publish("s", {"inspection_id": "a"})
    queue.publish("s", {"inspection_id": "b"})
    assert queue.depth("s") == 2
    got = queue.consume("s", "w1", count=1, block_ms=10)
    assert len(got) == 1 and got[0][1] == {"inspection_id": "a"} and got[0][2] == 1
    queue.ack("s", got[0][0])
    assert queue.depth("s") == 1


def test_unacked_message_is_redelivered(queue):
    queue.publish("s", {"inspection_id": "x"})
    first = queue.consume("s", "w1", count=1, block_ms=10)
    # worker 1 không ack (chết / lỗi tạm thời); lease = 0 nên worker 2 nhận lại
    again = queue.consume("s", "w2", count=1, block_ms=10)
    assert again and again[0][1] == {"inspection_id": "x"} and again[0][2] >= 2
    queue.ack("s", again[0][0])
    assert queue.depth("s") == 0
    assert first[0][1] == again[0][1]


def test_empty_returns_after_block(queue):
    assert queue.consume("empty", "w", count=1, block_ms=10) == []
