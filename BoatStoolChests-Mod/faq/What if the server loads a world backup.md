# What happens when the server loads a world backup?

The chest contents come back with the world, because they are saved with the boat. The mod also keeps a timestamped copy of its journal for every world save (the last 20) and uses the matching one, so restored chests are not reported as having lost items.
