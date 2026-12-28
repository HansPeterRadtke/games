#include "../../../core/game_core.hpp"
#include <cstdint>
#if defined(_WIN32)
#define GAMECORE_API __declspec(dllexport)
#else
#define GAMECORE_API
#endif
extern "C" {
struct GameCoreHandle { gamecore::World* world; };
GAMECORE_API GameCoreHandle* gamecore_create() {
    auto* h = new GameCoreHandle{new gamecore::World()};
    gamecore::Entity player;
    player.id = 1;
    player.transform.position = gamecore::Vec3(-2,0,0);
    h->world->add_entity(player);
    h->world->add_static_box(gamecore::Aabb(gamecore::Vec3(0,0,-1), gamecore::Vec3(0.5,1.1,1)));
    return h;
}
GAMECORE_API void gamecore_destroy(GameCoreHandle* h) { if (!h) return; delete h->world; delete h; }
GAMECORE_API void gamecore_move(GameCoreHandle* h, double x, double z, std::uint64_t seq) {
    if (h) h->world->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Move,x,0,z,seq));
}
GAMECORE_API void gamecore_jump(GameCoreHandle* h, std::uint64_t seq) {
    if (h) h->world->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Jump,0,0,0,seq));
}
GAMECORE_API void gamecore_step(GameCoreHandle* h) { if (h) h->world->step(); }
GAMECORE_API double gamecore_player_x(GameCoreHandle* h) { return h ? h->world->player().transform.position.x : 0.0; }
GAMECORE_API double gamecore_player_y(GameCoreHandle* h) { return h ? h->world->player().transform.position.y : 0.0; }
GAMECORE_API double gamecore_player_z(GameCoreHandle* h) { return h ? h->world->player().transform.position.z : 0.0; }
GAMECORE_API int gamecore_player_grounded(GameCoreHandle* h) { return h && h->world->player().grounded ? 1 : 0; }
}
