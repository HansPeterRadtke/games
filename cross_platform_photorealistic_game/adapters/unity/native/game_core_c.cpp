#include "../../../core/game_core.hpp"
#include <cstdint>
#include <cstring>
#if defined(_WIN32)
#define GAMECORE_API __declspec(dllexport)
#else
#define GAMECORE_API
#endif
extern "C" {
struct GameCoreHandle { gamecore::World* world; };
GAMECORE_API GameCoreHandle* gamecore_create() {
    auto* h = new GameCoreHandle{new gamecore::World()};
    gamecore::Entity player; player.id=1; player.transform.position=gamecore::Vec3(-2,0,0);
    h->world->add_entity(player);
    h->world->add_static_box(gamecore::Aabb(gamecore::Vec3(0,0,-1),gamecore::Vec3(0.5,0.8,1)));
    h->world->add_static_box(gamecore::Aabb(gamecore::Vec3(3,0,-0.55),gamecore::Vec3(4,0.9,0.55)));
    h->world->add_interactable(gamecore::Interactable{42,gamecore::Vec3(3.5,0.9,0),1.7,false});
    return h;
}
GAMECORE_API void gamecore_destroy(GameCoreHandle* h) { if(!h)return; delete h->world; delete h; }
GAMECORE_API void gamecore_move(GameCoreHandle* h,double x,double z,std::uint64_t seq) {
    if(h) h->world->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Move,x,0,z,seq));
}
GAMECORE_API void gamecore_jump(GameCoreHandle* h,std::uint64_t seq) {
    if(h) h->world->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Jump,0,0,0,seq));
}
GAMECORE_API int gamecore_interact(GameCoreHandle* h,std::uint32_t id) { return h && h->world->interact(id) ? 1 : 0; }
GAMECORE_API int gamecore_interactable_activated(GameCoreHandle* h,std::uint32_t id) {
    if(!h) return 0;
    for(const auto& v:h->world->interactables()) {
        if(v.id==id) return v.activated?1:0;
    }
    return 0;
}
GAMECORE_API void gamecore_step(GameCoreHandle* h) { if(h)h->world->step(); }
GAMECORE_API double gamecore_player_x(GameCoreHandle* h) { return h?h->world->player().transform.position.x:0.0; }
GAMECORE_API double gamecore_player_y(GameCoreHandle* h) { return h?h->world->player().transform.position.y:0.0; }
GAMECORE_API double gamecore_player_z(GameCoreHandle* h) { return h?h->world->player().transform.position.z:0.0; }
GAMECORE_API int gamecore_player_grounded(GameCoreHandle* h) { return h&&h->world->player().grounded?1:0; }
GAMECORE_API int gamecore_snapshot_size(GameCoreHandle* h) { return h?static_cast<int>(h->world->save_snapshot().size()):0; }
GAMECORE_API int gamecore_snapshot_copy(GameCoreHandle* h,char* dst,int capacity) {
    if(!h||!dst||capacity<=0) return -1;
    const auto s=h->world->save_snapshot();
    if(capacity<static_cast<int>(s.size()))return -static_cast<int>(s.size());
    std::memcpy(dst,s.data(),s.size()); return static_cast<int>(s.size());
}
GAMECORE_API int gamecore_snapshot_load(GameCoreHandle* h,const char* src,int length) {
    if(!h||!src||length<=0) return 0;
    return h->world->load_snapshot(std::string(src,static_cast<std::size_t>(length)))?1:0;
}
}
