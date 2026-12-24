"""홍보 영상의 순서표. (재료, 재료 안의 시작 초, 길이 초, 글, 글을 아래에 놓는가). 모두 63초"""


def CUTS(T, line, NS, BHS, PAPER, AMBER, DIM):
    def say(who, what): return [(who, NS, 30, DIM, 2), (what, NS, 60, PAPER, 2)]
    return [
        (None, 0, 3.0, say(T('엄마', 'Mom'), T('밥은 먹었니?', 'Have you eaten?')), False),
        (None, 0, 1.5, say(T('나', 'Me'), T('응. 먹었어.', 'Yeah. I have.')), False),
        ('hill', 2.0, 4.5, line('예비군 훈련 첫날, 전쟁이 시작됐다', 'On the first day of reserve training, the war began', 46), True),
        ('line', 1.0, 3.0, line('집까지 41킬로미터', '41 kilometers from home'), True),
        ('line2', 1.5, 3.0, None, True),
        ('charge', 1.2, 1.5, None, True),
        ('hunt', .4, 3.75, None, True),
        ('gunner2', 1.2, 2.25, None, True),
        ('street', 2.4, 1.5, None, True),
        ('street', 8.6, 3.0, line('1,000 대 1,000', '1,000 vs. 1,000', 72), True),
        ('flares', 1.0, 3.0, None, True),
        ('scope', T(14.2, 15.6), 1.5, None, True),
        ('gunnery', 6.0, 3.0, None, True),
        ('blow', .43, 6.0, None, True),          # 1.93초에 터진다: 음악이 끊기는 36초
        (None, 0, 3.0, line('누구와 함께 집에 갈 것인가', 'Who will you bring home?', 58), False),
        ('town', 28.0, 1.5, None, True),
        ('town', 34.0, 1.5, None, True),
        ('after', 10.0, 4.5, line('나흘. 세 번의 선택.', 'Four days. Three choices.', 48), True),
        ('after', 38.0, 3.0, None, True),
        (None, 0, 6.0, [(T('귀가', 'THE WAY HOME'), BHS, T(230, 150), PAPER, T(14, 6)), (T('THE WAY HOME', '귀 가'), BHS, 44, AMBER, 12)], False),
        (None, 0, 3.0, line('스팀 찜 목록에 담아 주세요', 'Wishlist on Steam', 46), False),
    ]
