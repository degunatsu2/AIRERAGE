# Poly Haven（地面の写真の絵）

ステージの背景の地面・岩山・雪山に貼る写真の絵。配布元は Poly Haven（https://polyhaven.com/）。ライセンスは CC0 1.0
（クレジットは任意。配布するゲームのクレジットに「Textures: Poly Haven (polyhaven.com)」と書く）。

1K の JPG の色の絵（`*_diff_1k.jpg`）と法線の絵（OpenGL 形式 `*_nor_gl_1k.jpg`）だけを使う。2026-11-19 にクラウドの環境から
Poly Haven の API（api.polyhaven.com・dl.polyhaven.org）で取得した。

| フォルダ | 使う所 |
|---|---|
| `rock_face_03/` | 火山の火口の壁・遠くの火山・縁の岩、雪山の岩の部分 |
| `snow_02/` | 雪山の雪、雪原の雪の地面と針葉樹の雪 |
| `leafy_grass/` | 陸上競技場の芝生 |
| `forest_ground_04/` | 恐怖の館の森の地面と墓場・農園の土 |
| `concrete_floor_02/` | 埠頭の岸壁の奥行き |
| `clean_asphalt/` | ビル街の手前の大通りの車道（2026-11-25。`Editor/Stages/CityStreet`）、路地裏の通りの路面と断面の表層（2026-12-10。`AlleyStructures`） |
| `concrete_pavers/` | ビル街の手前の大通りの歩道（インターロッキングブロック。2026-11-25）、路地裏の店の前の土間（2026-12-10） |
| `japanese_zelkova_bark/` | 秋の森の巨大な木の幹・枝・根（ケヤキの樹皮。2026-12-02） |
| `trident_maple_bark/` | 秋の森の奥の木の幹、切り株、倒木（トウカエデの樹皮。2026-12-02） |
| `leaves_forest_ground/` | 秋の森の地面の上の面（落ち葉の積もった森の地面。2026-12-02） |
| `weathered_planks/` | 秋の森の木の中の板の床、ロープウェイの駅の板（2026-12-02） |
| `japanese_stone_wall/` | からくり屋敷の池の護岸と崖の石垣（日本の野面積みの石垣。2026-12-08） |
| `river_small_rocks/` | からくり屋敷の池の底の州浜と、洞窟の床の砂利・断面の礫の層（2026-12-08） |
| `marble_cliff_01/` | からくり屋敷の洞窟の石灰岩の壁・天井・鍾乳石、崖の下の岩盤（2026-12-08） |
| `rusty_painted_metal/` | 雪原と海の船の外板（赤い塗装と縦の錆の筋。2026-12-09） |
| `metal_plate/` | 雪原と海の船の甲板と船倉の床（縞鋼板。2026-12-09） |
| `rusty_metal_02/` | 雪原と海の船のマスト・甲板室・見張り台（白い塗装と錆の点。2026-12-09） |
| `oak_veneer_01/` | キッチンの戸棚の扉と引き出しの面材・側板・棚の板（オークの突板。2026-12-09） |
| `kitchen_wood/` | キッチンのまな板（ニスを塗った木の板。2026-12-09） |
| `mossy_stone_wall/` | 恐怖の館の納骨堂・牢屋・テラスの切石と石の床（苔むした石積み。2026-12-09） |
| `roof_slates_02/` | 恐怖の館の納屋と牢屋の屋根（スレートの瓦。2026-12-09） |
| `old_planks_02/` | 恐怖の館の納屋の壁と干し草の床・カカシの柱・昇降台の板・空飛ぶ棺（古い板。2026-12-09） |
| `dark_brick_wall/` | 恐怖の館の鐘楼と煙突（黒ずんだれんが。2026-12-09） |

貼り方は `Editor/Stages/TerrainSculpt`（`ApplyPhotos`・`GroundMaterial`）とシェーダー `Airerage/TerrainRock`（世界の位置から三方向に
投影し、色は台本のまま絵の明暗と凹凸だけを足す）。
