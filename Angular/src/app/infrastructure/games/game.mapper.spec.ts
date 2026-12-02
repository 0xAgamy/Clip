import { toGame, toGamePage } from './game.mapper';

describe('game mappers', () => {
  it('maps a game contract and keeps a numeric id', () => {
    expect(toGame({ id: 7, name: 'Hades II', coverUrl: 'https://cdn/cover.png' })).toEqual({
      id: 7,
      name: 'Hades II',
      coverUrl: 'https://cdn/cover.png',
    });
  });

  it('keeps a missing cover as null', () => {
    expect(toGame({ id: 3, name: 'Celeste', coverUrl: null })).toEqual({
      id: 3,
      name: 'Celeste',
      coverUrl: null,
    });
  });

  it('maps a paged game result', () => {
    const page = toGamePage({
      items: [
        { id: 1, name: 'Baldur', coverUrl: null },
        { id: 2, name: 'Hollow', coverUrl: 'https://cdn/hollow.png' },
      ],
      page: 2,
      pageSize: 20,
      totalCount: 42,
      totalPages: 3,
    });

    expect(page.items.map((game) => game.name)).toEqual(['Baldur', 'Hollow']);
    expect(page).toMatchObject({
      page: 2,
      pageSize: 20,
      totalCount: 42,
      totalPages: 3,
    });
  });
});
