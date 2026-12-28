#include "game_core.hpp"
#include <cmath>
#include <iostream>
using namespace gamecore;
static void tick(World&w,int n){for(int i=0;i<n;++i)w.step();}
static void require(bool ok,const char* msg){if(!ok){std::cerr<<"FAIL "<<msg<<"\n"; std::exit(1);}}
int main(){
  World w; Entity p; p.id=1; p.transform.position=Vec3(-2,0,0); w.add_entity(p);
  w.add_static_box(Aabb(Vec3(0,0,-1),Vec3(0.5,1.1,1)));
  bool blocked=false;
  w.enqueue(InputCommand(InputCommand::Type::Move,1,0,0,1));
  for(int i=0;i<40;++i){ w.step(); for(const auto&e:w.events()) if(e.type==Event::Type::Blocked) blocked=true; }
  require(w.player().transform.position.x < 0.0,"movement reached obstacle side");
  require(blocked,"solid fence blocks direct movement");
  w.enqueue(InputCommand(InputCommand::Type::Jump,0,0,0,2)); tick(w,8);
  for(int i=0;i<60;++i){ w.enqueue(InputCommand(InputCommand::Type::Move,1,0,0,static_cast<std::uint64_t>(3+i))); w.step(); }
  require(w.player().transform.position.x > 0.5,"jumped fence and continued movement");
  auto snap=w.save_snapshot(); auto before=w.player().transform.position; World w2; require(w2.load_snapshot(snap),"snapshot reload succeeds"); require(std::abs(w2.player().transform.position.x-before.x)<1e-12,"reloaded x matches"); require(std::abs(w2.player().transform.position.y-before.y)<1e-12,"reloaded y matches");
  std::cout << "PASS authoritative movement, collision, jump-over-fence, save/reload\n";
}
