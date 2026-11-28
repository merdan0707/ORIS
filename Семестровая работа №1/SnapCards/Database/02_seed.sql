-- SnapCards — справочники и пользователи
-- Запуск (после 01_schema.sql):  psql -U <user> -d snapcards -f db/02_seed.sql
-- ============================================================================


-- ---------- Справочники ------------------------------------------------------

INSERT INTO series (slug, name, sort_order) VALUES
    ('collection-level-1-14', 'Collection Level 1-14', 50),
    ('none', 'No source', 99),
    ('recruit-season', 'Recruit Season', 50),
    ('season-pass', 'Season Pass', 50),
    ('series-1', 'Series 1', 1),
    ('series-2', 'Series 2', 2),
    ('series-3', 'Series 3', 3),
    ('series-4', 'Series 4', 4),
    ('series-5', 'Series 5', 5),
    ('starter-card', 'Starter Card', 0)
ON CONFLICT (slug) DO NOTHING;


INSERT INTO artists (slug, name) VALUES
    ('ario-anindito', 'Ario Anindito'),
    ('combo-break', 'Combo Break'),
    ('dardo-studios', 'Dardo Studios'),
    ('dave-wilkins', 'Dave Wilkins'),
    ('david-nakayama', 'David Nakayama'),
    ('devoted', 'Devoted'),
    ('diogo-saito', 'Diogo Saito'),
    ('eduard-petrovich', 'Eduard Petrovich'),
    ('eduardo-francisco', 'Eduardo Francisco'),
    ('eduardo-mello', 'Eduardo Mello'),
    ('eric-guerrero', 'Eric Guerrero'),
    ('ibraim-roberson', 'Ibraim Roberson'),
    ('ivan-shavrin', 'Ivan Shavrin'),
    ('jason-kang', 'Jason Kang'),
    ('jomaro-kindred', 'Jomaro Kindred'),
    ('jonboy-meyers', 'Jonboy Meyers'),
    ('joverine', 'Joverine'),
    ('juancarlos-henriquez', 'Juancarlos Henriquez'),
    ('marco-failla', 'Marco Failla'),
    ('philip-tan', 'Philip Tan'),
    ('roberto-di-salvo', 'Roberto Di Salvo'),
    ('ryan-benjamin', 'Ryan Benjamin'),
    ('ryan-kinnaird', 'Ryan Kinnaird'),
    ('ryan-pasibe', 'Ryan Pasibe'),
    ('sanford-greene', 'Sanford Greene'),
    ('simone-buonfantino', 'Simone Buonfantino'),
    ('system-studios', 'System Studios'),
    ('tim-tsang', 'Tim Tsang'),
    ('tom-raney', 'Tom Raney'),
    ('virgilio-d-ambrosio', 'Virgilio D''Ambrosio'),
    ('whilce-portacio', 'Whilce Portacio')
ON CONFLICT (slug) DO NOTHING;


INSERT INTO abilities (slug, name) VALUES
    ('activate', 'Activate'),
    ('destroy', 'Destroy'),
    ('discard', 'Discard'),
    ('move', 'Move'),
    ('no-ability', 'No Ability'),
    ('on-reveal', 'On Reveal'),
    ('ongoing', 'Ongoing')
ON CONFLICT (slug) DO NOTHING;


INSERT INTO categories (slug, name) VALUES
    ('guardians-of-the-galaxy', 'Guardians Of The Galaxy'),
    ('hydra', 'HYDRA'),
    ('shield', 'S.H.I.E.L.D.')
ON CONFLICT (slug) DO NOTHING;


-- ---------- Пользователи -----------------------------------------------------
-- Демо-аккаунты (пароли смените перед публикацией):
--   admin / Admin123!  — роль admin (админ-панель)
--   user  / User123!   — роль user  (обычный аккаунт)
-- Хэш: PBKDF2-HMAC-SHA256, 100000 итераций, соль 16 байт, ключ 32 байта,
-- формат PBKDF2$<итерации>$<соль base64>$<хэш base64>.

INSERT INTO users (username, email, password_hash, role) VALUES
    ('admin', 'admin@snapcards.local',
     'PBKDF2$100000$ABEiM0RVZneImaq7zN3u/w==$eDh9NKddpwgeM6+ZLeY3+1vk2zlCod7Gi7bOTnsEG7U=', 'admin'),
    ('user',  'user@snapcards.local',
     'PBKDF2$100000$Dx4tPEtaaXiHlqW0w9Lh8A==$F8ThxJI+Bg51ipadmR4C2jpoRm+cfnmhpdvLO/QP+hE=', 'user');
