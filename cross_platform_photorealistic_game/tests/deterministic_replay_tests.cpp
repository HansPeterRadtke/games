#include "game_core.hpp"
#include <cstdint>
#include <iostream>
#include <string>

using namespace gamecore;

static World make_world() {
  World w;
  Entity p; p.id=1; p.transform.position=Vec3(-2,0,0); w.add_entity(p);
  w.add_static_box(Aabb(Vec3(.0,0,-1),Vec3(.5,.8,1)));
  w.add_interactable(Interactable{42,Vec3(3.5,.9,0),1.7,false});
  return w;
}

static std::string run_sequence() {
  World w=make_world();
  std::uint64_t seq=1;
  for(int tick=0;tick<600;++tick) {
    double x=(tick<180 || tick>=360) ? 1.0 : 0.0;
    double z=(tick>=180 && tick<360) ? .35 : 0.0;
    w.enqueue(InputCommand(InputCommand::Type::Move,x,0,z,seq++));
    if(tick==75) w.enqueue(InputCommand(InputCommand::Type::Jump,0,0,0,seq++));
    if(tick==430) w.interact(42);
    w.step();
  }
  return w.save_snapshot();
}

static std::uint64_t fnv1a64(const std::string& value) {
  std::uint64_t hash=14695981039346656037ULL;
  for(unsigned char c:value) {
    hash^=c;
    hash*=1099511628211ULL;
  }
  return hash;
}

int main(){
  const auto a=run_sequence();
  const auto b=run_sequence();
  if(a!=b) { std::cerr << "FAIL deterministic replay snapshots differ\n"; return 1; }
  const auto digest=fnv1a64(a);
  if(digest!=9460587543353609245ULL) { std::cerr << "FAIL golden replay digest drifted: " << digest << "\n"; return 2; }
  std::cout << "PASS deterministic replay bytes identical; size=" << a.size()
            << " fnv1a64=" << digest << "\n";
}
