# HomeLens chart

```sh
helm install homelens oci://ghcr.io/spydersoft-consulting/charts/homelens --version <version>
```

By default it keeps a SQLite database and its master key on a `ReadWriteOnce` volume mounted at `/data`. It publishes no route until `route.main` is enabled.

For Postgres, turn off `persistence.data` and give the container `Database__Provider=postgres`, `Database__ConnectionString` and `HOMELENS_MASTER_KEY` from a secret. Settings are listed in the [repository README](https://github.com/spydersoft-consulting/homelens#settings-and-storage).

There is no sign-in yet. Publish it only on a network you trust.
